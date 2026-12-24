using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Zelar.Api.Modules.Team;

namespace Zelar.Tests;

/// <summary>Emergência: atender, encerrar e a ficha.</summary>
public sealed partial class PatientTests
{
    [Fact]
    public async Task C7_2_Primeira_resposta_para_o_som()
    {
        var (team, id) = await TriggeredByCaregiverAsync();

        await ReadAsync(await RespondAsync(team.Family, team.PatientId, id, "coming"));
        await ReadAsync(await RespondAsync(team.Family, team.PatientId, id, "seen"));
        await ReadAsync(await RespondAsync(team.Owner, team.PatientId, id, "seen"));

        var active = await ReadAsync(await GetActiveAsync(team.Caregiver, team.PatientId));
        Assert.Equal(
            ["coming", "seen"],
            active["responders"]!.AsArray().Select(responder => Text(responder!, "action")).Order());
    }

    [Fact]
    public async Task C7_4_Quem_atendeu_encerra()
    {
        var (team, id) = await TriggeredByCaregiverAsync();
        await ReadAsync(await RespondAsync(team.Family, team.PatientId, id, "coming"));

        var closed = await ReadAsync(await CloseEmergencyAsync(team.Family, team.PatientId, id, "resolved"));
        var repeated = await CloseEmergencyAsync(team.Owner, team.PatientId, id, "resolved");
        var different = await CloseEmergencyAsync(team.Owner, team.PatientId, id, "mistake");
        var lateResponse = await RespondAsync(team.Owner, team.PatientId, id, "seen");

        Assert.Equal("resolved", closed["closed"]!["outcome"]!.GetValue<string>());
        Assert.Equal(HttpStatusCode.OK, repeated.StatusCode);
        var problem = await AssertErrorAsync(different, HttpStatusCode.Conflict, "emergency_closed");
        Assert.Equal("resolved", problem.GetProperty("current").GetProperty("closed").GetProperty("outcome").GetString());
        await AssertErrorAsync(lateResponse, HttpStatusCode.Conflict, "emergency_closed");
        // Quem já tinha respondido pode reenviar.
        await ReadAsync(await RespondAsync(team.Family, team.PatientId, id, "coming"));
        Assert.DoesNotContain("emergency", await NoticeKindsAsync(team.Owner));
    }

    [Fact]
    public async Task C7_4_Responsavel_encerra_sem_resposta()
    {
        var (team, id) = await TriggeredByCaregiverAsync();

        await ReadAsync(await CloseEmergencyAsync(team.Owner, team.PatientId, id, "resolved"));
    }

    [Fact]
    public async Task C7_4_Quem_disparou_so_marca_engano()
    {
        var (team, id) = await TriggeredByCaregiverAsync();

        var resolved = await CloseEmergencyAsync(team.Caregiver, team.PatientId, id, "resolved");

        await AssertErrorAsync(resolved, HttpStatusCode.Forbidden, "forbidden");
        await ReadAsync(await CloseEmergencyAsync(team.Caregiver, team.PatientId, id, "mistake"));
    }

    [Fact]
    public async Task Who_did_not_get_the_alarm_or_did_not_answer_cannot_act()
    {
        var (team, id) = await TriggeredByCaregiverAsync();
        var (offShift, _) = await AddNewMemberAsync(team.PatientId, Role.Caregiver);

        await AssertErrorAsync(
            await RespondAsync(offShift, team.PatientId, id, "seen"), HttpStatusCode.Forbidden, "forbidden");
        await AssertErrorAsync(
            await RespondAsync(team.Caregiver, team.PatientId, id, "seen"), HttpStatusCode.Forbidden, "forbidden");
        foreach (var client in (HttpClient[])[offShift, team.Family])
        {
            await AssertErrorAsync(
                await CloseEmergencyAsync(client, team.PatientId, id, "mistake"),
                HttpStatusCode.Forbidden, "forbidden");
        }
    }

    [Fact]
    public async Task Non_member_and_removed_member_get_404_on_every_emergency_route()
    {
        var (team, id) = await TriggeredByCaregiverAsync();
        var (stranger, _) = await SignUpAsync();
        var (removed, removedId) = await SignUpAsync();
        await AddMemberAsync(removedId, team.PatientId, Role.Responsible, removedAt: _clock.Now.AddDays(1));

        foreach (var client in (HttpClient[])[stranger, removed])
        {
            var responses = new[]
            {
                await GetActiveAsync(client, team.PatientId),
                await RespondAsync(client, team.PatientId, id, "seen"),
                await CloseEmergencyAsync(client, team.PatientId, id, "mistake"),
                await client.GetAsync(Route(team.PatientId, "emergency-sheet"), Cancellation),
            };
            Assert.All(responses, response => Assert.Equal(HttpStatusCode.NotFound, response.StatusCode));
        }

        await AssertErrorAsync(
            await TriggerAsync(stranger, team.PatientId, NewEmergency()), HttpStatusCode.NotFound, "not_found");
    }

    [Fact]
    public async Task Closing_twice_at_once_keeps_one_outcome()
    {
        var (team, id) = await TriggeredByCaregiverAsync();

        var responses = await Task.WhenAll(
            CloseEmergencyAsync(team.Owner, team.PatientId, id, "resolved"),
            CloseEmergencyAsync(team.Caregiver, team.PatientId, id, "mistake"));

        Assert.Equal(
            [HttpStatusCode.OK, HttpStatusCode.Conflict], responses.Select(response => response.StatusCode).Order());
    }

    [Fact]
    public async Task Answering_and_closing_at_once_leave_a_consistent_record()
    {
        var (team, id) = await TriggeredByCaregiverAsync();

        var responses = await Task.WhenAll(
            RespondAsync(team.Family, team.PatientId, id, "seen"),
            RespondAsync(team.Family, team.PatientId, id, "coming"),
            CloseEmergencyAsync(team.Owner, team.PatientId, id, "resolved"));

        Assert.All(responses, response => Assert.Contains(
            response.StatusCode, (HttpStatusCode[])[HttpStatusCode.OK, HttpStatusCode.Conflict]));
        await UsingDatabaseAsync(async database => Assert.True(
            await database.EmergencyResponses.CountAsync(entity => entity.EmergencyId == id, Cancellation) <= 1));
    }

    [Fact]
    public async Task C7_5_Ficha_so_com_remedios_ativos()
    {
        var team = await TeamAsync();
        await AddItemAsync(team.Owner, team.PatientId, "medications", NewMedication());
        var suspended = await AddItemAsync(team.Owner, team.PatientId, "medications", NewMedication("Dipirona"));
        await ReadAsync(await SuspendAsync(team.Owner, team.PatientId, "medications", suspended, "Acabou"));
        await ReadAsync(await team.Owner.PostAsJsonAsync(
            Route(team.PatientId, "contacts"), NewContact(), Cancellation));

        var sheet = await GetAsync(team.Caregiver, Route(team.PatientId, "emergency-sheet"));

        Assert.Equal("R. das Flores, 120, Ap 32, São Paulo", Text(sheet, "address"));
        Assert.Equal("""["Losartana 50 mg"]""", sheet["medications"]!.ToJsonString());
        Assert.Equal("Farmácia", Text(Assert.Single(sheet["contacts"]!.AsArray())!, "name"));
        var synced = await GetAsync(team.Caregiver, $"/api/v1/sync/changes?patientId={team.PatientId}");
        Assert.Equal(sheet.ToJsonString(), synced["emergencySheet"]!.ToJsonString());
        await UsingDatabaseAsync(async database => Assert.Single(await database.AuditEntries
            .Where(entry => entry.PatientId == team.PatientId && entry.EntityType == "EmergencySheet")
            .ToListAsync(Cancellation)));
    }

    private async Task<(Team Team, Guid EmergencyId)> TriggeredByCaregiverAsync()
    {
        var team = await TeamAsync();
        var emergency = await ReadAsync(await TriggerAsync(team.Caregiver, team.PatientId, NewEmergency()));
        return (team, Id(emergency));
    }
}
