using System.Net;
using System.Text.Json.Nodes;
using Zelar.Api.Modules.Team;

namespace Zelar.Tests;

/// <summary>Os avisos por horário da escala.</summary>
public sealed partial class PatientTests
{
    [Fact]
    public async Task C6_Sem_confirmacao_24h_ao_cuidador_e_12h_ao_responsavel()
    {
        var team = await TeamAsync();
        await ScheduleAsync(team.Owner, team.PatientId, NewShift(team.CaregiverId, Local(4, 8), Local(4, 16)));

        await RunJobsAtAsync(Local(3, 8));
        await RunJobsAsync();
        var unconfirmed = Assert.Single(await KindsOfAsync(team.Caregiver, "shift_unconfirmed"));
        Assert.True(unconfirmed["pending"]!.GetValue<bool>());
        Assert.Empty(await KindsOfAsync(team.Owner, "shift_unconfirmed"));

        await RunJobsAtAsync(Local(3, 20));
        var informed = Assert.Single(await KindsOfAsync(team.Owner, "shift_unconfirmed"));
        Assert.False(informed["pending"]!.GetValue<bool>());
        Assert.Equal("""["view"]""", informed["actions"]!.ToJsonString());

        await ActAsync(team.Caregiver, unconfirmed, "confirm_shift");
        await RunJobsAsync();
        Assert.Empty(await KindsOfAsync(team.Owner, "shift_unconfirmed"));
    }

    [Fact]
    public async Task Dia_de_serie_sem_aviso_proprio_e_cobrado_pela_confirmacao()
    {
        var team = await TeamAsync();
        await SeriesAsync(team.Owner, team.PatientId, team.CaregiverId);

        await RunJobsAtAsync(Local(9, 8));

        var item = Assert.Single(await KindsOfAsync(team.Caregiver, "shift_unconfirmed"));
        Assert.StartsWith("qui 10 jan", Text(item, "detail"));
    }

    [Fact]
    public async Task Plantao_que_comecou_sai_das_pendencias()
    {
        var team = await TeamAsync();
        await ScheduleAsync(team.Owner, team.PatientId, NewShift(team.CaregiverId, Local(20, 8), Local(20, 16)));
        await RunJobsAsync();
        Assert.Single(await KindsOfAsync(team.Caregiver, "shift_assigned"));

        await RunJobsAtAsync(Local(20, 8));

        Assert.Empty(await KindsOfAsync(team.Caregiver, "shift_assigned"));
        Assert.Empty(await KindsOfAsync(team.Caregiver, "shift_unconfirmed"));
    }

    [Fact]
    public async Task C6_Lembrete_de_1h_e_turno_nao_iniciado()
    {
        var team = await TeamAsync();
        var shift = await ScheduleAsync(
            team.Owner, team.PatientId, NewShift(team.CaregiverId, Local(3, 8), Local(3, 16)));
        await ReadAsync(await ConfirmAsync(team.Caregiver, team.PatientId, shift));

        await RunJobsAtAsync(Local(3, 7));
        var reminder = Assert.Single(await KindsOfAsync(team.Caregiver, "shift_reminder"));
        Assert.Equal("""["start_shift","view"]""", reminder["actions"]!.ToJsonString());

        await RunJobsAtAsync(Local(3, 8).AddMinutes(30));
        await RunJobsAsync();
        Assert.Empty(await KindsOfAsync(team.Caregiver, "shift_reminder"));
        var late = Assert.Single(await KindsOfAsync(team.Caregiver, "late_shift_start"));
        Assert.True(late["pending"]!.GetValue<bool>());
        var informed = Assert.Single(await KindsOfAsync(team.Owner, "late_shift_start"));
        Assert.False(informed["pending"]!.GetValue<bool>());

        await ReadAsync(await StartShiftAsync(team.Caregiver, team.PatientId, NewStart()));

        Assert.Empty(await KindsOfAsync(team.Caregiver, "late_shift_start"));
        Assert.Empty(await KindsOfAsync(team.Owner, "late_shift_start"));
    }

    [Fact]
    public async Task C6_Turno_vago_nas_24h_volta_a_avisar_e_aceita_Me_prontifico()
    {
        var team = await TeamAsync();
        await ScheduleAsync(team.Owner, team.PatientId, NewShift(team.CaregiverId, Local(3, 0), Local(3, 16)));
        await RunJobsAtAsync(Local(2, 10));
        Assert.Empty(await KindsOfAsync(team.Caregiver, "shift_vacant"));

        await RunJobsAtAsync(Local(2, 17));
        await RunJobsAsync();
        var vacant = Assert.Single(await KindsOfAsync(team.Caregiver, "shift_vacant"));
        Assert.Equal("""["volunteer","view"]""", vacant["actions"]!.ToJsonString());
        Assert.Empty(await KindsOfAsync(team.Family, "shift_vacant"));

        var done = await ActAsync(team.Caregiver, vacant, "volunteer");
        await ActAsync(team.Caregiver, vacant, "volunteer");

        Assert.StartsWith("Você se prontificou às ", Text(done, "outcome"));
        var request = Assert.Single(await KindsOfAsync(team.Owner, "volunteer_requested"));
        await ActAsync(team.Owner, request, "approve");
        await RunJobsAsync();
        Assert.DoesNotContain(
            await KindsOfAsync(team.Caregiver, "shift_vacant"), item => item["outcome"] is null);
    }

    [Fact]
    public async Task Vago_coberto_sai_e_o_que_volta_a_vagar_avisa_de_novo()
    {
        var team = await TeamAsync();
        await ScheduleAsync(team.Owner, team.PatientId, NewShift(team.CaregiverId, Local(3, 0), Local(3, 8)));
        await RunJobsAtAsync(Local(2, 10));
        var vacant = Assert.Single(await KindsOfAsync(team.Caregiver, "shift_vacant"));
        var cover = await ScheduleAsync(
            team.Owner, team.PatientId, NewShift(team.CaregiverId, Local(3, 8), Local(3, 23)));
        await RunJobsAsync();
        Assert.DoesNotContain(
            await KindsOfAsync(team.Caregiver, "shift_vacant"), item => Text(item, "subjectId") == Text(vacant, "subjectId"));
        await AssertErrorAsync(
            await PostActionAsync(team.Caregiver, vacant, "volunteer"), HttpStatusCode.NotFound, "not_found");

        Assert.True((await DeleteShiftAsync(team.Owner, team.PatientId, cover)).IsSuccessStatusCode);
        await RunJobsAsync();
        Assert.Contains(
            await KindsOfAsync(team.Caregiver, "shift_vacant"),
            item => Text(item, "subjectId") == Text(vacant, "subjectId"));
    }

    [Fact]
    public async Task C6_Turno_vago_sem_nenhum_turno_avisa_cada_dia_e_aceita_Me_prontifico()
    {
        var team = await TeamAsync();

        await RunJobsAtAsync(Local(2, 10));
        await RunJobsAsync();

        var vacant = Assert.Single(await KindsOfAsync(team.Caregiver, "shift_vacant"));
        Assert.Equal("qui 3 jan, 00:00–00:00", Text(vacant, "detail"));
        await ActAsync(team.Caregiver, vacant, "volunteer");
        Assert.Single(await KindsOfAsync(team.Owner, "volunteer_requested"));

        await RunJobsAtAsync(Local(3, 10));
        var next = Assert.Single(await KindsOfAsync(team.Caregiver, "shift_vacant"), item => item["outcome"] is null);
        Assert.Equal("sex 4 jan, 00:00–00:00", Text(next, "detail"));
    }

    [Fact]
    public async Task Me_prontifico_pela_Caixa_depois_de_pedir_pela_Escala()
    {
        var team = await TeamAsync();
        await RunJobsAtAsync(Local(2, 10));
        var vacant = Assert.Single(await KindsOfAsync(team.Caregiver, "shift_vacant"));
        await ReadAsync(await VolunteerAsync(team.Caregiver, team.PatientId, NewRequest(Local(3, 0), Local(4, 0))));

        await ActAsync(team.Caregiver, vacant, "volunteer");

        var done = Assert.Single(await KindsOfAsync(team.Caregiver, "shift_vacant"));
        Assert.StartsWith("Você se prontificou às ", Text(done, "outcome"));
        Assert.Single(await KindsOfAsync(team.Owner, "volunteer_requested"));
    }

    [Fact]
    public async Task C5_8_Vago_a_menos_de_6h_nao_oferece_Me_prontifico()
    {
        var team = await TeamAsync();

        await RunJobsAtAsync(Local(2, 19));

        var vacant = Assert.Single(await KindsOfAsync(team.Caregiver, "shift_vacant"));
        Assert.Equal("""["view"]""", vacant["actions"]!.ToJsonString());
        await AssertErrorAsync(
            await PostActionAsync(team.Caregiver, vacant, "volunteer"), HttpStatusCode.Conflict, "request_too_late");
    }

    [Fact]
    public async Task Confirmar_na_ultima_hora_nao_apaga_o_lembrete()
    {
        var team = await TeamAsync();
        var shift = await ScheduleAsync(
            team.Owner, team.PatientId, NewShift(team.CaregiverId, Local(3, 8), Local(3, 16)));
        await RunJobsAtAsync(Local(3, 7));

        await ReadAsync(await ConfirmAsync(team.Caregiver, team.PatientId, shift));
        await RunJobsAsync();

        Assert.Single(await KindsOfAsync(team.Caregiver, "shift_reminder"));
        await AdvanceToAsync(Local(3, 7).AddMinutes(30));
        await ReadAsync(await StartShiftAsync(team.Caregiver, team.PatientId, NewStart()));
        Assert.Empty(await KindsOfAsync(team.Caregiver, "shift_reminder"));
    }
}
