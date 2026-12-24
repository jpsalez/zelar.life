using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using Zelar.Api.Modules.Shifts;
using Zelar.Api.Modules.Team;

namespace Zelar.Tests;

/// <summary>"Me prontifico": pedir, aprovar, desistir e vencer.</summary>
public sealed partial class PatientTests
{
    [Fact]
    public async Task C5_7_Pedido_nao_cobre()
    {
        var (owner, patientId, caregiver, _) = await CareTeamAsync(Role.Caregiver);
        var draft = NewRequest(Local(5, 8), Local(5, 16));

        var created = await VolunteerAsync(caregiver, patientId, draft);
        var again = await VolunteerAsync(caregiver, patientId, draft);
        var sameSlot = await VolunteerAsync(caregiver, patientId, NewRequest(Local(5, 8), Local(5, 16)));
        var schedule = await GetScheduleAsync(owner, patientId, 5, 6);

        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        Assert.Equal(HttpStatusCode.OK, again.StatusCode);
        Assert.Equal(Id(await ReadAsync(created)), Id(await ReadAsync(sameSlot)));
        Assert.Empty(schedule["shifts"]!.AsArray());
        Assert.Single(schedule["gaps"]!.AsArray());
        Assert.Single((await GetAsync(caregiver, MyRequests)).AsArray());
        Assert.Single((await GetAsync(owner, MyRequests)).AsArray());
        Assert.Equal(["volunteer_requested"], await NoticeKindsAsync(owner));
    }

    [Fact]
    public async Task Me_prontifico_so_num_vago_futuro_com_6h_de_antecedencia()
    {
        var (owner, patientId, caregiver, caregiverId) = await CareTeamAsync(Role.Caregiver);
        await ScheduleAsync(owner, patientId, NewShift(caregiverId, Local(3, 8), Local(3, 16)));

        var covered = await VolunteerAsync(caregiver, patientId, NewRequest(Local(3, 12), Local(3, 18)));
        var past = await VolunteerAsync(caregiver, patientId, NewRequest(Local(1, 8), Local(1, 16)));
        var soon = await VolunteerAsync(caregiver, patientId, NewRequest(Local(2, 4), Local(2, 8)));
        var overnight = await VolunteerAsync(caregiver, patientId, NewRequest(Local(4, 22), Local(5, 6)));

        await AssertErrorAsync(covered, HttpStatusCode.Conflict, "not_vacant");
        await AssertErrorAsync(past, HttpStatusCode.Conflict, "not_vacant");
        await AssertErrorAsync(soon, HttpStatusCode.Conflict, "request_too_late");
        Assert.Equal(HttpStatusCode.Created, overnight.StatusCode);
    }

    [Fact]
    public async Task Me_prontifico_exige_papel_de_cuidador()
    {
        var (owner, _) = await SignUpAsync();
        var patientId = await CreatePatientAsync(owner);

        var response = await VolunteerAsync(owner, patientId, NewRequest(Local(5, 8), Local(5, 16)));

        await AssertErrorAsync(response, HttpStatusCode.Forbidden, "forbidden");
    }

    [Theory]
    [InlineData(10, 48)]
    [InlineData(3, 27)]
    public async Task C5_8_Vence_em_2_dias_ou_6h_antes(int day, int hours)
    {
        var (owner, patientId, caregiver, _) = await CareTeamAsync(Role.Caregiver);
        var request = await ReadAsync(
            await VolunteerAsync(caregiver, patientId, NewRequest(Local(day, 8), Local(day, 16))));
        var expiresAt = _clock.Now.AddHours(hours);

        _clock.Now = expiresAt;
        (owner, _) = await AddNewMemberAsync(patientId, Role.Responsible);
        var answer = await AnswerAsync(owner, patientId, request, accept: true);
        await RunJobsAsync();
        await RunJobsAsync();

        Assert.Equal(expiresAt, Instant(request, "expiresAt"));
        await AssertErrorAsync(answer, HttpStatusCode.Conflict, "request_closed");
        await UsingDatabaseAsync(async database => Assert.Equal(
            ShiftRequestStatus.Expired,
            (await database.ShiftRequests.SingleAsync(entity => entity.Id == Id(request), Cancellation)).Status));
    }

    [Fact]
    public async Task Aprovar_cria_turno_confirmado_e_recusa_os_sobrepostos()
    {
        var (owner, patientId, caregiver, caregiverId) = await CareTeamAsync(Role.Caregiver);
        var (other, _) = await AddNewMemberAsync(patientId, Role.Caregiver);
        var winner = await ReadAsync(
            await VolunteerAsync(caregiver, patientId, NewRequest(Local(5, 8), Local(5, 16))));
        var loser = await ReadAsync(await VolunteerAsync(other, patientId, NewRequest(Local(5, 12), Local(5, 20))));

        var approved = await ReadAsync(await AnswerAsync(owner, patientId, winner, accept: true));
        var again = await AnswerAsync(owner, patientId, winner, accept: true);
        var late = await AnswerAsync(owner, patientId, loser, accept: true);
        var schedule = await GetScheduleAsync(owner, patientId, 5, 6);

        Assert.Equal("accepted", Text(approved, "status"));
        Assert.Equal(HttpStatusCode.OK, again.StatusCode);
        await AssertErrorAsync(late, HttpStatusCode.Conflict, "request_closed");
        var shift = Assert.Single(schedule["shifts"]!.AsArray())!;
        Assert.Equal("scheduled", Text(shift, "status"));
        Assert.Equal(caregiverId, Id(shift["caregiver"]!));
    }

    [Fact]
    public async Task Duas_aprovacoes_sobrepostas_ao_mesmo_tempo_criam_um_turno()
    {
        var (owner, patientId, caregiver, _) = await CareTeamAsync(Role.Caregiver);
        var (other, _) = await AddNewMemberAsync(patientId, Role.Caregiver);
        var first = await ReadAsync(
            await VolunteerAsync(caregiver, patientId, NewRequest(Local(5, 8), Local(5, 16))));
        var second = await ReadAsync(await VolunteerAsync(other, patientId, NewRequest(Local(5, 8), Local(5, 16))));

        var responses = await RaceAsync(
            patientId, () => AnswerAsync(owner, patientId, first, accept: true),
            () => AnswerAsync(owner, patientId, second, accept: true));

        var refused = Assert.Single(responses, response => response.StatusCode != HttpStatusCode.OK);
        await AssertErrorAsync(refused, HttpStatusCode.Conflict, "request_closed");
        Assert.Equal(1, await CountShiftsAsync(patientId));
    }

    [Fact]
    public async Task Aprovar_e_desistir_ao_mesmo_tempo_so_vale_um()
    {
        var (owner, patientId, caregiver, _) = await CareTeamAsync(Role.Caregiver);
        var request = await ReadAsync(
            await VolunteerAsync(caregiver, patientId, NewRequest(Local(5, 8), Local(5, 16))));

        var responses = await RaceAsync(
            patientId, () => AnswerAsync(owner, patientId, request, accept: true),
            () => caregiver.DeleteAsync(Route(patientId, $"shift-requests/{Id(request)}"), Cancellation));

        var refused = Assert.Single(responses, response => !response.IsSuccessStatusCode);
        await AssertErrorAsync(refused, HttpStatusCode.Conflict, "request_closed");
    }

    [Fact]
    public async Task So_quem_pediu_desiste()
    {
        var (owner, patientId, caregiver, _) = await CareTeamAsync(Role.Caregiver);
        var request = await ReadAsync(
            await VolunteerAsync(caregiver, patientId, NewRequest(Local(5, 8), Local(5, 16))));
        var route = Route(patientId, $"shift-requests/{Id(request)}");

        var byOwner = await owner.DeleteAsync(route, Cancellation);
        var first = await caregiver.DeleteAsync(route, Cancellation);
        var again = await caregiver.DeleteAsync(route, Cancellation);

        await AssertErrorAsync(byOwner, HttpStatusCode.Forbidden, "forbidden");
        Assert.Equal(HttpStatusCode.NoContent, first.StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, again.StatusCode);
    }

    [Fact]
    public async Task C1_7_Pedido_cancelado_pela_remocao_e_exportado_e_auditado()
    {
        var (owner, patientId, caregiver, caregiverId) = await CareTeamAsync(Role.Caregiver);
        await SeriesAsync(owner, patientId, caregiverId, firstDay: 4);
        var request = await ReadAsync(
            await VolunteerAsync(caregiver, patientId, NewRequest(Local(3, 16), Local(3, 20))));

        await owner.DeleteAsync(Route(patientId, $"members/{caregiverId}"), Cancellation);
        var export = await GetAsync(owner, Route(patientId, "export"));

        var exported = Assert.Single(export["shiftRequests"]!.AsArray())!;
        Assert.Equal("canceled", Text(exported, "status"));
        Assert.Equal("Carla", Text(Assert.Single(export["shiftSeries"]!.AsArray())!, "caregiver"));
        await UsingDatabaseAsync(async database => Assert.True(await database.AuditEntries.AnyAsync(
            entry => entry.EntityId == Id(request) && entry.Action == "cancel", Cancellation)));
    }

    private const string MyRequests = "/api/v1/me/requests";

    private static JsonObject NewRequest(DateTimeOffset start, DateTimeOffset end) =>
        new() { ["id"] = Guid.CreateVersion7(), ["start"] = start, ["end"] = end };

    private static Task<HttpResponseMessage> VolunteerAsync(HttpClient client, Guid patientId, JsonObject request) =>
        client.PostAsJsonAsync(Route(patientId, "shift-requests"), request, Cancellation);

    private static Task<HttpResponseMessage> AnswerAsync(
        HttpClient client, Guid patientId, JsonNode request, bool accept) =>
        client.PostAsJsonAsync(
            Route(patientId, $"shift-requests/{Id(request)}/answer"), new { accept }, Cancellation);
}
