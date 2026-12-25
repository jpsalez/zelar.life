using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using Zelar.Api.Modules.Team;

namespace Zelar.Tests;

/// <summary>Emergência: disparo, destinatários, reenvio e disparo offline.</summary>
public sealed partial class PatientTests
{
    [Theory]
    [InlineData("button")]
    [InlineData("vitals")]
    [InlineData("assistant")]
    public async Task C7_1_Cada_origem_dispara(string source)
    {
        var team = await TeamAsync();

        var response = await TriggerAsync(team.Caregiver, team.PatientId, NewEmergency(source));

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var emergency = await ReadAsync(response);
        Assert.Equal(source, Text(emergency, "source"));
        Assert.Equal("Carla", Text(emergency, "triggeredBy"));
        Assert.True(emergency["isMine"]!.GetValue<bool>());
        Assert.False(emergency["canRespond"]!.GetValue<bool>());
        Assert.False(emergency["canClose"]!.GetValue<bool>());
        Assert.True(emergency["canMarkMistake"]!.GetValue<bool>());
    }

    [Fact]
    public async Task C6_Emergencia_destinatarios()
    {
        var team = await TeamAsync();
        var (onShift, _) = await AddNewMemberAsync(team.PatientId, Role.Caregiver);
        await ReadAsync(await StartShiftAsync(onShift, team.PatientId, NewStart()));

        var emergency = await ReadAsync(await TriggerAsync(team.Family, team.PatientId, NewEmergency()));

        Assert.False(emergency["nobodyNotified"]!.GetValue<bool>());
        foreach (var recipient in (HttpClient[])[team.Owner, onShift])
        {
            var item = Assert.Single(await InboxAsync(recipient), item => Text(item, "kind") == "emergency");
            Assert.Equal("Emergência: Dona Maria", Text(item, "title"));
            Assert.True(item["pending"]!.GetValue<bool>());
            Assert.DoesNotContain("segredo", item.ToJsonString());
        }

        Assert.DoesNotContain("emergency", await NoticeKindsAsync(team.Caregiver));
        Assert.DoesNotContain("emergency", await NoticeKindsAsync(team.Family));
    }

    [Fact]
    public async Task Sole_responsible_is_told_that_nobody_was_notified()
    {
        var (owner, _) = await SignUpAsync();
        var patientId = await CreatePatientAsync(owner);

        var emergency = await ReadAsync(await TriggerAsync(owner, patientId, NewEmergency()));

        Assert.True(emergency["nobodyNotified"]!.GetValue<bool>());
    }

    [Fact]
    public async Task Emergency_works_without_consent()
    {
        var team = await TeamAsync();
        await team.Owner.PostAsync(Route(team.PatientId, "consent/revoke"), null, Cancellation);

        var response = await TriggerAsync(team.Caregiver, team.PatientId, NewEmergency());

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        await ReadAsync(await team.Owner.GetAsync(Route(team.PatientId, "emergency-sheet"), Cancellation));
    }

    [Fact]
    public async Task Wrong_clock_and_long_reason_are_accepted_and_marked()
    {
        var team = await TeamAsync();
        var draft = NewEmergency();
        draft["startedAt"] = _clock.Now.AddHours(3);
        draft["reason"] = new string('a', 199) + "😀";

        var emergency = await ReadAsync(await TriggerAsync(team.Caregiver, team.PatientId, draft));

        Assert.True(emergency["checkClock"]!.GetValue<bool>());
        Assert.Equal(new string('a', 199), Text(emergency, "reason"));
    }

    [Theory]
    [InlineData(null, false)]
    [InlineData("ontem", true)]
    [InlineData("2030-01-02T01:00:00Z", true)]
    [InlineData("2030-01-02T02:00:00Z", false)]
    public async Task Device_time_header_never_blocks_the_trigger(string? header, bool checkClock)
    {
        var team = await TeamAsync();
        using var request = new HttpRequestMessage(HttpMethod.Post, Route(team.PatientId, "emergencies"))
        {
            Content = JsonContent.Create(NewEmergency()),
        };
        if (header is not null)
        {
            request.Headers.Add("X-Device-Time", header);
        }

        var response = await team.Caregiver.SendAsync(request, Cancellation);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.Equal(checkClock, (await ReadAsync(response))["checkClock"]!.GetValue<bool>());
    }

    [Fact]
    public async Task Patient_waiting_for_deletion_can_still_trigger()
    {
        var team = await TeamAsync();
        await ReadAsync(await RequestDeletionAsync(team.Owner, team.PatientId));

        var response = await TriggerAsync(team.Caregiver, team.PatientId, NewEmergency());

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.Single(await InboxAsync(team.Owner), item => Text(item, "kind") == "emergency");
    }

    [Fact]
    public async Task C10_1_Reenvio_de_emergencia_nao_duplica()
    {
        var team = await TeamAsync();
        var draft = NewEmergency();
        await ReadAsync(await TriggerAsync(team.Caregiver, team.PatientId, draft));

        var repeated = await TriggerAsync(team.Caregiver, team.PatientId, draft);
        var byAnother = await TriggerAsync(team.Family, team.PatientId, draft);

        Assert.Equal(HttpStatusCode.OK, repeated.StatusCode);
        await AssertErrorAsync(byAnother, HttpStatusCode.Conflict, "id_in_use");
        Assert.Single(await InboxAsync(team.Owner), item => Text(item, "kind") == "emergency");

        draft["closed"] = new JsonObject { ["outcome"] = "mistake" };
        var closed = await ReadAsync(await TriggerAsync(team.Caregiver, team.PatientId, draft));
        Assert.Equal("mistake", closed["closed"]!["outcome"]!.GetValue<string>());
        Assert.DoesNotContain("emergency", await NoticeKindsAsync(team.Owner));
    }

    [Fact]
    public async Task Simultaneous_triggers_keep_one_open_and_merge_the_other()
    {
        var team = await TeamAsync();
        var drafts = new[] { NewEmergency(), NewEmergency() };

        var responses = await Task.WhenAll(
            TriggerAsync(team.Caregiver, team.PatientId, drafts[0]),
            TriggerAsync(team.Family, team.PatientId, drafts[1]));

        Assert.Equal(
            [HttpStatusCode.OK, HttpStatusCode.Created], responses.Select(response => response.StatusCode).Order());
        var ids = new List<Guid>();
        foreach (var response in responses)
        {
            ids.Add(Id(await ReadAsync(response)));
        }

        var activeId = Assert.Single(ids.Distinct());
        Assert.Single(await InboxAsync(team.Owner), item => Text(item, "kind") == "emergency");

        // O id juntado vale para a aberta.
        var mergedId = drafts.Select(Id).Single(id => id != activeId);
        var closed = await ReadAsync(await CloseEmergencyAsync(team.Owner, team.PatientId, mergedId, "resolved"));
        Assert.Equal(activeId, Id(closed));
    }

    [Fact]
    public async Task C10_Encerrada_offline_nao_toca()
    {
        var team = await TeamAsync();
        var draft = NewEmergency();
        draft["startedAt"] = _clock.Now.AddMinutes(-25);
        draft["closed"] = new JsonObject { ["outcome"] = "mistake", ["at"] = _clock.Now.AddMinutes(-20) };

        var emergency = await ReadAsync(await TriggerAsync(team.Caregiver, team.PatientId, draft));

        Assert.Equal("mistake", emergency["closed"]!["outcome"]!.GetValue<string>());
        var item = Assert.Single(await InboxAsync(team.Owner), item => Text(item, "kind") == "emergency");
        Assert.False(item["pending"]!.GetValue<bool>());
        Assert.Equal("Emergência às 22:35, enviada às 23:00", Text(item, "title"));
        Assert.Equal(HttpStatusCode.NoContent, (await GetActiveAsync(team.Owner, team.PatientId)).StatusCode);
    }

    [Fact]
    public async Task C10_Engano_dado_antes_de_o_primeiro_envio_chegar_encerra_no_reenvio()
    {
        var team = await TeamAsync();
        var draft = NewEmergency();
        draft["startedAt"] = _clock.Now.AddMinutes(-5);
        await ReadAsync(await TriggerAsync(team.Caregiver, team.PatientId, draft));
        Assert.Contains("emergency", await NoticeKindsAsync(team.Owner));
        draft["closed"] = new JsonObject { ["outcome"] = "mistake", ["at"] = _clock.Now.AddMinutes(-4) };
        _clock.Now = _clock.Now.AddMinutes(1);

        var byAnother = await TriggerAsync(team.Family, team.PatientId, draft);
        var closed = await ReadAsync(await TriggerAsync(team.Caregiver, team.PatientId, draft));

        await AssertErrorAsync(byAnother, HttpStatusCode.Conflict, "id_in_use");
        Assert.Equal("mistake", Text(closed["closed"]!, "outcome"));
        // Vale a partir de agora: a família ouviu o alarme até aqui.
        Assert.Equal(_clock.Now, Instant(closed["closed"]!, "at"));
        Assert.DoesNotContain("emergency", await NoticeKindsAsync(team.Owner));
        Assert.Equal(HttpStatusCode.NoContent, (await GetActiveAsync(team.Owner, team.PatientId)).StatusCode);
    }

    [Fact]
    public async Task C10_Engano_antigo_reenviado_nao_encerra_o_que_outro_pediu_depois()
    {
        var team = await TeamAsync();
        var draft = NewEmergency();
        draft["startedAt"] = _clock.Now.AddMinutes(-5);
        await ReadAsync(await TriggerAsync(team.Owner, team.PatientId, draft));
        _clock.Now = _clock.Now.AddMinutes(1);
        await ReadAsync(await TriggerAsync(team.Caregiver, team.PatientId, NewEmergency()));
        draft["closed"] = new JsonObject { ["outcome"] = "mistake", ["at"] = _clock.Now.AddMinutes(-5) };

        var resent = await ReadAsync(await TriggerAsync(team.Owner, team.PatientId, draft));

        Assert.Null(resent["closed"]);
        await ReadAsync(await GetActiveAsync(team.Owner, team.PatientId));
    }

    [Fact]
    public async Task Offline_closure_without_permission_still_rings()
    {
        var team = await TeamAsync();
        var draft = NewEmergency();
        draft["closed"] = new JsonObject { ["outcome"] = "resolved" };

        var emergency = await ReadAsync(await TriggerAsync(team.Caregiver, team.PatientId, draft));

        Assert.Null(emergency["closed"]);
        Assert.Single(await InboxAsync(team.Owner), item => item["pending"]!.GetValue<bool>()
            && Text(item, "kind") == "emergency");
    }

    [Fact]
    public async Task C10_7_Removido_envia_o_fato_anterior_sem_ler_o_que_e_dos_outros()
    {
        var team = await TeamAsync();
        var (removed, removedId) = await SignUpAsync();
        await AddMemberAsync(removedId, team.PatientId, Role.Caregiver, removedAt: _clock.Now);
        await ReadAsync(await TriggerAsync(team.Family, team.PatientId, NewEmergency()));
        var later = NewEmergency();
        var earlier = NewEmergency();
        earlier["startedAt"] = _clock.Now.AddMinutes(-10);

        var refused = await TriggerAsync(removed, team.PatientId, later);
        var accepted = await ReadAsync(await TriggerAsync(removed, team.PatientId, earlier));

        await AssertErrorAsync(refused, HttpStatusCode.Forbidden, "forbidden");
        Assert.Equal(earlier["id"]!.GetValue<Guid>(), Id(accepted));
        Assert.Empty(accepted["responders"]!.AsArray());
    }

    [Theory]
    [InlineData(23, HttpStatusCode.Created)]
    [InlineData(25, HttpStatusCode.Forbidden)]
    public async Task Removed_member_can_only_trigger_for_24_hours(int hoursAfter, HttpStatusCode expected)
    {
        var team = await TeamAsync();
        var (removed, removedId) = await SignUpAsync();
        var removedAt = _clock.Now.AddHours(-hoursAfter);
        await AddMemberAsync(removedId, team.PatientId, Role.Caregiver, removedAt);
        var draft = NewEmergency();
        draft["startedAt"] = removedAt.AddMinutes(-10);

        var response = await TriggerAsync(removed, team.PatientId, draft);

        Assert.Equal(expected, response.StatusCode);
    }

    [Fact]
    public async Task Emergencies_are_exported_and_purged_with_the_patient()
    {
        var team = await TeamAsync();
        var emergency = await ReadAsync(await TriggerAsync(team.Caregiver, team.PatientId, NewEmergency()));
        await ReadAsync(await RespondAsync(team.Owner, team.PatientId, Id(emergency), "coming"));
        await TriggerAsync(team.Family, team.PatientId, NewEmergency());

        var export = await GetAsync(team.Owner, Route(team.PatientId, "export"));

        Assert.Equal(2, export["emergencies"]!.AsArray().Count);
        await ReadAsync(await RequestDeletionAsync(team.Owner, team.PatientId));
        _clock.Now = _clock.Now.AddDays(8);
        await RunJobsAsync();
        await UsingDatabaseAsync(async database => Assert.False(
            await database.Emergencies.AnyAsync(entity => entity.PatientId == team.PatientId, Cancellation)));
    }

    private JsonObject NewEmergency(string source = "button") => new()
    {
        ["id"] = Guid.CreateVersion7(),
        ["reason"] = "segredo: caiu no banheiro",
        ["source"] = source,
        ["startedAt"] = _clock.Now,
    };

    private static Task<HttpResponseMessage> TriggerAsync(HttpClient client, Guid patientId, JsonObject draft) =>
        client.PostAsJsonAsync(Route(patientId, "emergencies"), draft, Cancellation);

    private static Task<HttpResponseMessage> GetActiveAsync(HttpClient client, Guid patientId) =>
        client.GetAsync(Route(patientId, "emergencies/active"), Cancellation);

    private static Task<HttpResponseMessage> RespondAsync(
        HttpClient client, Guid patientId, Guid emergencyId, string action) =>
        client.PostAsJsonAsync(
            Route(patientId, $"emergencies/{emergencyId}/responses"), new { action }, Cancellation);

    private static Task<HttpResponseMessage> CloseEmergencyAsync(
        HttpClient client, Guid patientId, Guid emergencyId, string outcome) =>
        client.PostAsJsonAsync(
            Route(patientId, $"emergencies/{emergencyId}/close"), new { outcome }, Cancellation);
}
