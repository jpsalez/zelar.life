using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;

namespace Zelar.Tests;

/// <summary>A confirmação da série vale para os dias gerados depois; um pedido pendente por turno e pessoa.</summary>
public sealed partial class PatientTests
{
    [Theory]
    [InlineData("escala")]
    [InlineData("caixa")]
    public async Task Serie_confirmada_gera_os_dias_seguintes_ja_confirmados(string path)
    {
        var team = await TeamAsync();
        var shifts = await SeriesAsync(team.Owner, team.PatientId, team.CaregiverId);

        if (path == "escala")
        {
            await ReadAsync(await ConfirmFollowingAsync(team.Caregiver, team.PatientId, shifts[0]!));
        }
        else
        {
            await ActAsync(team.Caregiver, Assert.Single(await InboxAsync(team.Caregiver)), "confirm_shift");
        }

        await RunJobsAtAsync(Local(12, 8));

        await UsingDatabaseAsync(async database =>
        {
            var all = await database.Shifts.Where(shift => shift.PatientId == team.PatientId)
                .ToListAsync(Cancellation);
            Assert.True(all.Count > shifts.Count);
            Assert.All(all, shift => Assert.NotNull(shift.ConfirmedAt));
        });
        Assert.DoesNotContain(await InboxAsync(team.Caregiver), notice => notice["pending"]!.GetValue<bool>());
    }

    [Fact]
    public async Task Confirmar_so_um_dia_nao_confirma_a_serie_e_o_pedido_dos_seguintes_aceita_repeticao()
    {
        var team = await TeamAsync();
        var shifts = await SeriesAsync(team.Owner, team.PatientId, team.CaregiverId);

        var one = await ReadAsync(await ConfirmAsync(team.Caregiver, team.PatientId, shifts[0]!));
        var waiting = await CountAsync(database => database.Shifts.CountAsync(
            shift => shift.PatientId == team.PatientId && shift.ConfirmedAt == null, Cancellation));
        var following = await ConfirmFollowingAsync(team.Caregiver, team.PatientId, shifts[1]!);
        var again = await ConfirmFollowingAsync(team.Caregiver, team.PatientId, shifts[1]!);

        Assert.Equal("scheduled", Text(one, "status"));
        Assert.Equal(shifts.Count - 1, waiting);
        Assert.Equal(HttpStatusCode.OK, following.StatusCode);
        Assert.Equal(HttpStatusCode.OK, again.StatusCode);
        Assert.Equal(0, await CountAsync(database => database.Shifts.CountAsync(
            shift => shift.PatientId == team.PatientId && shift.ConfirmedAt == null, Cancellation)));
    }

    [Fact]
    public async Task Dias_confirmados_um_a_um_e_depois_os_seguintes_confirmam_a_serie()
    {
        var team = await TeamAsync();
        var shifts = await SeriesAsync(team.Owner, team.PatientId, team.CaregiverId);
        foreach (var shift in shifts)
        {
            await ReadAsync(await ConfirmAsync(team.Caregiver, team.PatientId, shift!));
        }

        var following = await ConfirmFollowingAsync(team.Caregiver, team.PatientId, shifts[0]!);
        var again = await ConfirmFollowingAsync(team.Caregiver, team.PatientId, shifts[0]!);
        await RunJobsAtAsync(Local(12, 8));

        Assert.Equal(HttpStatusCode.OK, following.StatusCode);
        Assert.Equal(HttpStatusCode.OK, again.StatusCode);
        await UsingDatabaseAsync(async database =>
        {
            var all = await database.Shifts.Where(shift => shift.PatientId == team.PatientId)
                .ToListAsync(Cancellation);
            Assert.True(all.Count > shifts.Count);
            Assert.All(all, shift => Assert.NotNull(shift.ConfirmedAt));
            Assert.Equal(1, await database.AuditEntries.CountAsync(
                entry => entry.EntityType == "ShiftSeries" && entry.Action == "confirm", Cancellation));
        });
    }

    [Fact]
    public async Task Lembrete_de_um_dia_da_serie_oferece_confirmar_este_e_os_seguintes()
    {
        var team = await TeamAsync();
        await SeriesAsync(team.Owner, team.PatientId, team.CaregiverId);
        await RunJobsAtAsync(Local(9, 8));
        var reminder = Assert.Single(await KindsOfAsync(team.Caregiver, "shift_unconfirmed"));

        var done = await ActAsync(team.Caregiver, reminder, "confirm_following");
        await RunJobsAtAsync(Local(12, 8));

        Assert.Equal(["confirm_shift", "decline_shift", "confirm_following"], ActionsOf(reminder));
        Assert.StartsWith("Você confirmou este e os seguintes às ", Text(done, "outcome"));
        Assert.Empty(await PendingKindsAsync(team.Caregiver));
        await UsingDatabaseAsync(async database =>
        {
            var coming = await database.Shifts
                .Where(shift => shift.PatientId == team.PatientId && shift.PlannedStart > Local(10, 0))
                .ToListAsync(Cancellation);
            Assert.True(coming.Count > 3);
            Assert.All(coming, shift => Assert.NotNull(shift.ConfirmedAt));
        });
    }

    [Fact]
    public async Task Lembrete_de_turno_avulso_nao_oferece_os_seguintes()
    {
        var team = await TeamAsync();
        await ScheduleAsync(team.Owner, team.PatientId, NewShift(team.CaregiverId, Local(4, 8), Local(4, 16)));

        await RunJobsAtAsync(Local(3, 8));

        var reminder = Assert.Single(await KindsOfAsync(team.Caregiver, "shift_unconfirmed"));
        Assert.Equal(["confirm_shift", "decline_shift"], ActionsOf(reminder));
    }

    [Fact]
    public async Task Serie_trocada_de_horario_volta_a_pedir_confirmacao()
    {
        var team = await TeamAsync();
        var shifts = await SeriesAsync(team.Owner, team.PatientId, team.CaregiverId);
        await ReadAsync(await ConfirmFollowingAsync(team.Caregiver, team.PatientId, shifts[0]!));
        var second = (await GetScheduleAsync(team.Owner, team.PatientId, 3, 4))["shifts"]![0]!;
        var change = NewShift(team.CaregiverId, Local(3, 9), Local(3, 17), Daily);
        change["version"] = second["version"]!.DeepClone();

        var replaced = await ReadAsync(await PutShiftAsync(team.Owner, team.PatientId, second, change, "following"));
        await RunJobsAtAsync(Local(12, 8));

        Assert.All(replaced.AsArray(), shift => Assert.Equal("awaiting_confirmation", Text(shift!, "status")));
        Assert.Equal(0, await CountAsync(database => database.Shifts.CountAsync(
            shift => shift.PatientId == team.PatientId && shift.CanceledAt == null && shift.ConfirmedAt != null
                && shift.PlannedStart > Local(3, 0),
            Cancellation)));
    }

    [Fact]
    public async Task So_quem_foi_escalado_confirma_os_seguintes()
    {
        var team = await TeamAsync();
        var shifts = await SeriesAsync(team.Owner, team.PatientId, team.CaregiverId);
        var (stranger, _) = await SignUpAsync();

        await AssertErrorAsync(
            await ConfirmFollowingAsync(team.Owner, team.PatientId, shifts[0]!), HttpStatusCode.Forbidden,
            "forbidden");
        await AssertErrorAsync(
            await ConfirmFollowingAsync(stranger, team.PatientId, shifts[0]!), HttpStatusCode.NotFound, "not_found");
        await AssertErrorAsync(
            await team.Caregiver.PostAsJsonAsync(
                Route(team.PatientId, $"shifts/{Id(shifts[0]!)}/confirm"), new { scope = "todos" }, Cancellation),
            HttpStatusCode.BadRequest, "validation");
    }

    [Theory]
    [InlineData("confirm_shift")]
    [InlineData("decline_shift")]
    public async Task C6_Lembrete_sem_confirmacao_substitui_o_plantao_escalado_e_a_resposta_resolve_tudo(
        string action)
    {
        var team = await TeamAsync();
        await ScheduleAsync(team.Owner, team.PatientId, NewShift(team.CaregiverId, Local(4, 8), Local(4, 16)));
        Assert.Equal(["shift_assigned"], await PendingKindsAsync(team.Caregiver));

        await RunJobsAtAsync(Local(3, 8));
        await RunJobsAsync();
        var pending = await PendingKindsAsync(team.Caregiver);
        await ActAsync(team.Caregiver, Assert.Single(await KindsOfAsync(team.Caregiver, "shift_unconfirmed")), action);

        Assert.Equal(["shift_unconfirmed"], pending);
        Assert.Empty(await PendingKindsAsync(team.Caregiver));
    }

    [Fact]
    public async Task C6_Lembrete_de_um_dia_da_serie_tira_o_pedido_da_serie()
    {
        var team = await TeamAsync();
        await SeriesAsync(team.Owner, team.PatientId, team.CaregiverId);

        await RunJobsAtAsync(Local(9, 8));

        Assert.Equal(["shift_unconfirmed"], await PendingKindsAsync(team.Caregiver));
    }

    private static Task<HttpResponseMessage> ConfirmFollowingAsync(HttpClient client, Guid patientId, JsonNode shift) =>
        client.PostAsJsonAsync(
            Route(patientId, $"shifts/{Id(shift)}/confirm"), new { scope = "following" }, Cancellation);

    private static string[] ActionsOf(JsonNode item) =>
        [.. item["actions"]!.AsArray().Select(action => action!.GetValue<string>())];

    private static async Task<string[]> PendingKindsAsync(HttpClient client) =>
        [
            .. (await InboxAsync(client))
                .Where(item => item["pending"]!.GetValue<bool>())
                .Select(item => Text(item, "kind")),
        ];
}
