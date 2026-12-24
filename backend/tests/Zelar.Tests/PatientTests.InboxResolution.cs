using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using Zelar.Api.Modules.Inbox;
using Zelar.Api.Modules.Team;

namespace Zelar.Tests;

/// <summary>Como o aviso sai da caixa: resolvido, agrupado, lido, desfeito ou sem acesso.</summary>
public sealed partial class PatientTests
{
    [Fact]
    public async Task C6_Resolvido_sai_para_todos()
    {
        var team = await TeamAsync();
        var (responsible, _) = await AddNewMemberAsync(team.PatientId, Role.Responsible);
        var incident = await ReadAsync(
            await PostRecordAsync(team.Caregiver, team.PatientId, NewRecord("incident")));
        await AskAsync(team.Caregiver, team.PatientId);
        var question = (await InboxAsync(team.Owner)).Single(item => Text(item, "kind") == "question");

        await ActAsync(team.Owner, question, "reply", "Pode sim");
        Assert.Equal(["incident"], await NoticeKindsAsync(responsible));

        Assert.True((await UndoRecordAsync(team.Caregiver, team.PatientId, incident, _clock.Now))
            .IsSuccessStatusCode);
        Assert.Empty(await NoticeKindsAsync(responsible));
        Assert.Empty(await NoticeKindsAsync(team.Family));
    }

    [Fact]
    public async Task C6_Registro_da_dose_resolve_o_aviso_dela()
    {
        var team = await TeamAsync();
        var taskId = await MedicationTaskAsync(team.Owner, team.PatientId);
        // Os lembretes e atrasos nascem na 4.2.
        await UsingDatabaseAsync(async database =>
        {
            await Notifier.NotifyAsync(
                database,
                new(team.PatientId, InboxKind.RecordToCheck, SubjectTypes.Dose, taskId, taskId, "Atraso", "",
                    _clock.Now),
                [team.CaregiverId], _clock.Now, Cancellation);
            await database.SaveChangesAsync(Cancellation);
        });

        await ReadAsync(await PostRecordAsync(team.Caregiver, team.PatientId, NewDose(taskId)));

        Assert.DoesNotContain("record_to_check", await NoticeKindsAsync(team.Caregiver));
    }

    [Fact]
    public async Task C6_Correcao_que_volta_a_nao_dada_avisa_de_novo()
    {
        var team = await TeamAsync();
        var dose = NewDose(await MedicationTaskAsync(team.Owner, team.PatientId), "notDone");
        dose["reason"] = "Recusou";
        var record = await ReadAsync(await PostRecordAsync(team.Caregiver, team.PatientId, dose));
        var change = NewChange(record);

        var done = await ReadAsync(await PutRecordAsync(team.Caregiver, team.PatientId, record, change));
        Assert.Empty(await NoticeKindsAsync(team.Owner));

        var back = NewChange(done);
        back["status"] = "notDone";
        back["reason"] = "Recusou";
        await ReadAsync(await PutRecordAsync(team.Caregiver, team.PatientId, done, back));
        Assert.Equal(["medication_missed"], await NoticeKindsAsync(team.Owner));
    }

    [Fact]
    public async Task C6_Tres_iguais_viram_um()
    {
        var team = await TeamAsync();
        for (var count = 0; count < 3; count++)
        {
            await ReadAsync(await PostRecordAsync(team.Caregiver, team.PatientId, NewRecord("incident")));
        }

        var group = Assert.Single(await InboxAsync(team.Owner));

        Assert.Equal(3, group["count"]!.GetValue<int>());
        Assert.Equal(3, group["children"]!.AsArray().Count);
        Assert.Equal("Ocorrência (3)", Text(group, "title"));
    }

    [Theory]
    [InlineData("inbox")]
    [InlineData("tasks")]
    [InlineData("handoff")]
    public async Task C2_6_Vi_a_mudanca_resolve_nos_tres_lugares(string place)
    {
        var care = await CareAsync();
        var versionId = await ChangeStrengthAsync(care);
        var item = (await InboxAsync(care.Caregiver)).Single(item => Text(item, "kind") == "medication_changed");

        if (place == "inbox")
        {
            await ActAsync(care.Caregiver, item, "confirm_change");
        }
        else if (place == "tasks")
        {
            var response = await care.Caregiver.PostAsJsonAsync(
                Route(care.PatientId, $"plan-changes/{versionId}/seen"), new { seenAt = _clock.Now }, Cancellation);
            Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        }
        else
        {
            await ReadAsync(await EndAsync(care, NewEnd(note: null)));
            await ReadAsync(await StartShiftAsync(care.Next, care.PatientId, NewStart()));
            var handoff = await ToReceiveAsync(care.Next, care.PatientId);
            Assert.True((await ReadHandoffAsync(care.Next, care, handoff)).IsSuccessStatusCode);
        }

        var (reader, other) = place == "handoff" ? (care.Next, care.Caregiver) : (care.Caregiver, care.Next);
        Assert.DoesNotContain(await InboxAsync(reader), notice => Pending(notice));
        Assert.Contains(await InboxAsync(other), notice => Pending(notice));

        static bool Pending(JsonNode notice) =>
            Text(notice, "kind") == "medication_changed" && notice["pending"]!.GetValue<bool>();
    }

    [Fact]
    public async Task C1_7_Sem_acesso_nao_ve_itens()
    {
        var team = await TeamAsync();
        await ScheduleAsync(team.Owner, team.PatientId, NewShift(team.CaregiverId, Local(3, 8), Local(3, 16)));
        var item = Assert.Single(await InboxAsync(team.Caregiver));

        await ReadAsync(await team.Owner.DeleteAsync(
            Route(team.PatientId, $"members/{team.CaregiverId}"), Cancellation));

        Assert.Empty(await InboxAsync(team.Caregiver));
        Assert.Equal(0, (await GetAsync(team.Caregiver, $"{Inbox}/pending-count"))["count"]!.GetValue<int>());
        await AssertErrorAsync(
            await team.Caregiver.PostAsync($"{Inbox}/{Id(item)}/read", null, Cancellation),
            HttpStatusCode.NotFound, "not_found");
    }

    [Fact]
    public async Task Item_de_outra_pessoa_da_404_e_acao_de_outro_tipo_nao_vale()
    {
        var team = await TeamAsync();
        await AskAsync(team.Caregiver, team.PatientId);
        var item = Assert.Single(await InboxAsync(team.Owner));

        foreach (var route in new[] { "read", "undo" })
        {
            await AssertErrorAsync(
                await team.Family.PostAsync($"{Inbox}/{Id(item)}/{route}", null, Cancellation),
                HttpStatusCode.NotFound, "not_found");
        }

        await AssertErrorAsync(
            await PostActionAsync(team.Owner, item, "approve"), HttpStatusCode.Conflict, "action_not_available");
    }

    [Fact]
    public async Task Marcar_tudo_como_lido_poupa_pendentes()
    {
        var team = await TeamAsync();
        await AskAsync(team.Caregiver, team.PatientId);
        await ReadAsync(await PostRecordAsync(team.Caregiver, team.PatientId, NewRecord("incident")));

        var response = await team.Owner.PostAsync($"{Inbox}/read-all", null, Cancellation);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Equal(
            [("incident", true), ("question", false)],
            (await InboxAsync(team.Owner))
                .Select(item => (Text(item, "kind"), item["read"]!.GetValue<bool>()))
                .Order());
        Assert.Equal(1, (await GetAsync(team.Owner, $"{Inbox}/pending-count"))["count"]!.GetValue<int>());
        var alerts = (await GetAsync(team.Owner, $"{Inbox}?filter=alerts&patientId={team.PatientId}")).AsArray();
        Assert.Equal("incident", Text(Assert.Single(alerts)!, "kind"));
    }

    [Fact]
    public async Task Desfazer_aprovacao_volta_o_pedido_por_um_minuto()
    {
        var team = await TeamAsync();
        await ReadAsync(await VolunteerAsync(team.Caregiver, team.PatientId, NewRequest(Local(5, 8), Local(5, 16))));
        var item = Assert.Single(await InboxAsync(team.Owner));
        await ActAsync(team.Owner, item, "approve");

        var undone = await ReadAsync(await UndoActionAsync(team.Owner, item));

        Assert.True(undone["pending"]!.GetValue<bool>());
        Assert.Empty((await GetScheduleAsync(team.Owner, team.PatientId, 5, 6))["shifts"]!.AsArray());
        Assert.Empty(await NoticeKindsAsync(team.Caregiver));
        await ActAsync(team.Owner, item, "reject");
        Assert.Equal(["request_answered"], await NoticeKindsAsync(team.Caregiver));
        _clock.Now = _clock.Now.AddMinutes(2);
        await AssertErrorAsync(await UndoActionAsync(team.Owner, item), HttpStatusCode.Conflict, "undo_expired");
    }

    [Fact]
    public async Task Sinal_e_decidido_pelo_responsavel()
    {
        var team = await TeamAsync();
        var signal = NewSignal(team.PatientId);
        await UsingDatabaseAsync(async database =>
        {
            database.Add(signal);
            await Notifier.NotifyAsync(
                database,
                new(team.PatientId, InboxKind.CareSignal, SubjectTypes.CareSignal, signal.Id.ToString(),
                    $"care_signal:{signal.Id}", "Sinal", "", _clock.Now),
                [team.OwnerId], _clock.Now, Cancellation);
            await database.SaveChangesAsync(Cancellation);
        });

        await ActAsync(team.Owner, Assert.Single(await InboxAsync(team.Owner)), "dismiss");

        await UsingDatabaseAsync(async database => Assert.Equal(
            CareSignalDecision.Dismissed,
            (await database.CareSignals.SingleAsync(entity => entity.Id == signal.Id, Cancellation)).Decision));
    }

    [Fact]
    public async Task Ler_o_grupo_marca_todos_os_itens_dele()
    {
        var team = await TeamAsync();
        for (var count = 0; count < 3; count++)
        {
            await ReadAsync(await PostRecordAsync(team.Caregiver, team.PatientId, NewRecord("incident")));
        }

        var group = Assert.Single(await InboxAsync(team.Owner));
        var response = await team.Owner.PostAsync($"{Inbox}/{Id(group)}/read", null, Cancellation);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        var read = Assert.Single(await InboxAsync(team.Owner));
        Assert.True(read["read"]!.GetValue<bool>());
        Assert.All(read["children"]!.AsArray(), child => Assert.True(child!["read"]!.GetValue<bool>()));
    }

    [Fact]
    public async Task C9_5_Expurgo_leva_avisos_duvidas_e_sinais()
    {
        var team = await TeamAsync();
        await AskAsync(team.Caregiver, team.PatientId);
        await UsingDatabaseAsync(async database =>
        {
            var item = await database.InboxItems.SingleAsync(
                entity => entity.PatientId == team.PatientId, Cancellation);
            database.Add(new Delivery
            {
                InboxItemId = item.Id,
                Channel = DeliveryChannel.Push,
                NextAttemptAt = _clock.Now,
            });
            database.Add(NewSignal(team.PatientId));
            await database.SaveChangesAsync(Cancellation);
        });

        await ReadAsync(await team.Owner.PostAsJsonAsync(
            Route(team.PatientId, "deletion"), new { confirmation = "Dona Maria" }, Cancellation));
        _clock.Now = _clock.Now.AddDays(8);
        await RunJobsAsync();

        await UsingDatabaseAsync(async database =>
        {
            Assert.False(await database.InboxItems.AnyAsync(
                item => item.PatientId == team.PatientId, Cancellation));
            Assert.False(await database.Questions.AnyAsync(
                entity => entity.PatientId == team.PatientId, Cancellation));
            Assert.False(await database.CareSignals.AnyAsync(
                entity => entity.PatientId == team.PatientId, Cancellation));
            Assert.False(await database.Deliveries.AnyAsync(Cancellation));
        });
    }

    private static CareSignal NewSignal(Guid patientId) => new()
    {
        PatientId = patientId,
        Kind = CareSignalKind.MealMissed,
        SubjectKey = "almoco",
        WindowEnd = new(2030, 1, 1),
        Evidence = [Guid.CreateVersion7()],
    };
}
