using Microsoft.EntityFrameworkCore;
using Zelar.Api.Modules.Inbox;
using Zelar.Api.Modules.Team;

namespace Zelar.Tests;

/// <summary>Quem recebe o quê, também quando a equipe ou o plano mudam.</summary>
public sealed partial class PatientTests
{
    [Fact]
    public async Task C6_Fora_da_escala_e_nao_posso_destinatarios()
    {
        var team = await TeamAsync();
        var (responsible, _) = await AddNewMemberAsync(team.PatientId, Role.Responsible);
        var shift = await ScheduleAsync(
            team.Owner, team.PatientId, NewShift(team.CaregiverId, Local(3, 8), Local(3, 16)));

        Assert.True((await DeclineAsync(team.Caregiver, team.PatientId, shift)).IsSuccessStatusCode);
        await ReadAsync(await StartShiftAsync(team.Caregiver, team.PatientId, NewStart()));

        foreach (var client in new[] { team.Owner, responsible })
        {
            Assert.Equal(["shift_off_schedule", "shift_off_schedule"], await NoticeKindsAsync(client));
        }

        Assert.Empty(await NoticeKindsAsync(team.Family));
        Assert.Empty(await NoticeKindsAsync(team.Caregiver));
    }

    [Fact]
    public async Task C6_Registro_a_conferir_vai_ao_responsavel_que_registrou_e_sai_com_a_dose_dupla()
    {
        var team = await TeamAsync();
        var taskId = await MedicationTaskAsync(team.Owner, team.PatientId);
        var first = await ReadAsync(await PostRecordAsync(team.Owner, team.PatientId, NewDose(taskId)));
        var second = NewDose(taskId);
        second["confirmDuplicate"] = true;

        await ReadAsync(await PostRecordAsync(team.Owner, team.PatientId, second));
        Assert.Equal(["record_to_check"], await NoticeKindsAsync(team.Owner));
        Assert.Empty(await NoticeKindsAsync(team.Family));
        Assert.DoesNotContain("record_to_check", await NoticeKindsAsync(team.Caregiver));

        Assert.True((await UndoRecordAsync(team.Owner, team.PatientId, first, _clock.Now)).IsSuccessStatusCode);
        Assert.Empty(await NoticeKindsAsync(team.Owner));
    }

    [Fact]
    public async Task Ex_membro_nao_recebe_a_resposta_da_duvida()
    {
        var team = await TeamAsync();
        var (asker, askerId) = await AddNewMemberAsync(team.PatientId, Role.Family);
        var question = await AskAsync(asker, team.PatientId);
        await ReadAsync(await team.Owner.DeleteAsync(Route(team.PatientId, $"members/{askerId}"), Cancellation));

        await ReadAsync(await AnswerQuestionAsync(team.Owner, team.PatientId, question, "Pode"));

        await UsingDatabaseAsync(async database => Assert.False(await database.InboxItems.AnyAsync(
            item => item.RecipientUserId == askerId && item.Kind == InboxKind.QuestionAnswered, Cancellation)));
    }

    [Fact]
    public async Task Mudanca_agendada_nao_tira_o_aviso_da_versao_vigente()
    {
        var team = await TeamAsync();
        var item = await AddItemAsync(team.Owner, team.PatientId, "medications", NewMedication());

        await ReadAsync(await PutItemAsync(
            team.Owner, team.PatientId, "medications", item, NewMedication(strength: "100 mg"),
            effectiveFrom: _clock.Now.AddDays(1)));

        Assert.Equal(["medication_changed", "medication_changed"], await NoticeKindsAsync(team.Caregiver));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Sem_profissional_a_mudanca_de_remedio_avisa_o_resto_da_familia(bool authorIsScheduled)
    {
        var (owner, ownerId) = await SignUpAsync();
        var patientId = await CreatePatientAsync(owner);
        var (family, _) = await AddNewMemberAsync(patientId, Role.Family);
        if (authorIsScheduled)
        {
            await ScheduleAsync(owner, patientId, NewShift(ownerId, Local(3, 8), Local(3, 16)));
        }

        await AddItemAsync(owner, patientId, "medications", NewMedication());

        Assert.Contains("medication_changed", await NoticeKindsAsync(family));
        Assert.DoesNotContain("medication_changed", await NoticeKindsAsync(owner));
    }

    [Fact]
    public async Task Quem_sai_do_cuidado_nao_fica_com_pendencia()
    {
        var team = await TeamAsync();
        await ScheduleAsync(team.Owner, team.PatientId, NewShift(team.CaregiverId, Local(3, 8), Local(3, 16)));
        await AddItemAsync(team.Owner, team.PatientId, "medications", NewMedication());

        await ReadAsync(await team.Owner.DeleteAsync(
            Route(team.PatientId, $"members/{team.CaregiverId}"), Cancellation));

        Assert.Equal(0, (await GetAsync(team.Caregiver, $"{Inbox}/pending-count"))["count"]!.GetValue<int>());
    }

    [Fact]
    public async Task Confirmar_a_versao_agendada_que_entrou_em_vigor_leva_as_anteriores()
    {
        var team = await TeamAsync();
        var medication = await AddItemAsync(team.Owner, team.PatientId, "medications", NewMedication());
        await ReadAsync(await PutItemAsync(
            team.Owner, team.PatientId, "medications", medication, NewMedication(strength: "100 mg"),
            effectiveFrom: _clock.Now.AddMinutes(5)));
        _clock.Now = _clock.Now.AddMinutes(10);
        var newest = (await InboxAsync(team.Caregiver)).Single(item => Text(item, "detail").Contains("Mudou"));

        await ActAsync(team.Caregiver, newest, "confirm_change");

        Assert.DoesNotContain(await InboxAsync(team.Caregiver), item => item["pending"]!.GetValue<bool>());
    }

    [Fact]
    public async Task Dose_dupla_desfeita_sai_mesmo_com_outro_motivo_para_conferir()
    {
        var team = await TeamAsync();
        var taskId = await MedicationTaskAsync(team.Owner, team.PatientId);
        var first = await ReadAsync(await PostRecordAsync(team.Owner, team.PatientId, NewDose(taskId)));
        var medication = (await GetAsync(team.Owner, Route(team.PatientId, "plan")))["medications"]![0]!;
        await ReadAsync(await PutItemAsync(
            team.Owner, team.PatientId, "medications", medication, NewMedication(strength: "100 mg")));
        var second = NewDose(taskId);
        second["planVersion"] = 1;
        await SendAsync(team.Owner, Item(team.PatientId, second));
        Assert.Equal(2, (await InboxAsync(team.Owner)).Length);

        Assert.True((await UndoRecordAsync(team.Owner, team.PatientId, first, _clock.Now)).IsSuccessStatusCode);

        var left = Assert.Single(await InboxAsync(team.Owner));
        Assert.Equal("Registro com plano antigo", Text(left, "title"));
    }
}
