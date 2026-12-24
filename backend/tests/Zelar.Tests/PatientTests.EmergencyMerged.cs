using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using Zelar.Api.Modules.Team;

namespace Zelar.Tests;

/// <summary>Disparo novo com uma emergência aberta: toca de novo, sem um encerrar o pedido do outro.</summary>
public sealed partial class PatientTests
{
    [Fact]
    public async Task New_trigger_on_a_forgotten_emergency_rings_again()
    {
        var (owner, _) = await SignUpAsync();
        var patientId = await CreatePatientAsync(owner);
        var (caregiver, _) = await AddNewMemberAsync(patientId, Role.Caregiver);
        var id = Id(await ReadAsync(await TriggerAsync(owner, patientId, NewEmergency())));
        _clock.Now = _clock.Now.AddMinutes(10);

        var joined = await ReadAsync(await TriggerAsync(caregiver, patientId, NewEmergency()));

        Assert.Equal(id, Id(joined));
        Assert.False(joined["nobodyNotified"]!.GetValue<bool>());
        Assert.True(joined["ringing"]!.GetValue<bool>());
        var item = Assert.Single(await InboxAsync(owner), item => Text(item, "kind") == "emergency");
        Assert.True(item["pending"]!.GetValue<bool>());
        var answered = await ReadAsync(await RespondAsync(owner, patientId, id, "coming"));
        Assert.False(answered["ringing"]!.GetValue<bool>());
    }

    [Fact]
    public async Task Answering_again_after_a_new_ring_stops_it()
    {
        var (team, id) = await TriggeredByCaregiverAsync();
        await ReadAsync(await RespondAsync(team.Owner, team.PatientId, id, "coming"));
        _clock.Now = _clock.Now.AddMinutes(5);
        await ReadAsync(await TriggerAsync(team.Family, team.PatientId, NewEmergency()));
        var ringing = await ReadAsync(await GetActiveAsync(team.Owner, team.PatientId));

        var answered = await ReadAsync(await RespondAsync(team.Owner, team.PatientId, id, "seen"));

        Assert.True(ringing["ringing"]!.GetValue<bool>());
        Assert.False(answered["ringing"]!.GetValue<bool>());
        var responder = Assert.Single(answered["responders"]!.AsArray())!;
        Assert.Equal("coming", Text(responder, "action"));
        Assert.Equal(_clock.Now, responder["at"]!.GetValue<DateTimeOffset>());
    }

    [Fact]
    public async Task Ring_with_nobody_else_says_nobody_was_notified()
    {
        var (owner, _) = await SignUpAsync();
        var patientId = await CreatePatientAsync(owner);
        var (caregiver, _) = await AddNewMemberAsync(patientId, Role.Caregiver);
        await ReadAsync(await TriggerAsync(caregiver, patientId, NewEmergency()));
        _clock.Now = _clock.Now.AddMinutes(1);

        var joined = await ReadAsync(await TriggerAsync(owner, patientId, NewEmergency()));

        Assert.True(joined["nobodyNotified"]!.GetValue<bool>());
        // Quem não é avisado de novo não perde o aviso que já tinha.
        Assert.Contains("emergency", await NoticeKindsAsync(owner));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Mistake_of_a_joined_trigger_keeps_the_other_emergency_open(bool byResend)
    {
        var (team, id) = await TriggeredByCaregiverAsync();
        var draft = NewEmergency();
        await ReadAsync(await TriggerAsync(team.Owner, team.PatientId, draft));
        var mergedId = draft["id"]!.GetValue<Guid>();
        draft["closed"] = new JsonObject { ["outcome"] = "mistake" };

        var response = byResend
            ? await TriggerAsync(team.Owner, team.PatientId, draft)
            : await CloseEmergencyAsync(team.Owner, team.PatientId, mergedId, "mistake");

        var active = await ReadAsync(response);
        Assert.Equal(id, Id(active));
        Assert.Null(active["closed"]);
        await ReadAsync(await GetActiveAsync(team.Owner, team.PatientId));
    }

    [Fact]
    public async Task Resolved_resent_by_a_joined_trigger_closes_the_open_emergency()
    {
        var (team, id) = await TriggeredByCaregiverAsync();
        var draft = NewEmergency();
        await ReadAsync(await TriggerAsync(team.Owner, team.PatientId, draft));
        draft["closed"] = new JsonObject { ["outcome"] = "resolved" };

        var closed = await ReadAsync(await TriggerAsync(team.Owner, team.PatientId, draft));

        Assert.Equal(id, Id(closed));
        Assert.Equal("resolved", closed["closed"]!["outcome"]!.GetValue<string>());
    }

    [Theory]
    [InlineData("mistake", 0, HttpStatusCode.OK)]
    [InlineData("resolved", -5, HttpStatusCode.OK)]
    [InlineData("resolved", 0, HttpStatusCode.NoContent)]
    public async Task First_send_closed_offline_only_ends_the_open_one_when_resolved_after_its_last_ring(
        string outcome, int minutes, HttpStatusCode active)
    {
        var (team, _) = await TriggeredByCaregiverAsync();
        _clock.Now = _clock.Now.AddMinutes(10);
        // Outro toque: o encerramento precisa ser posterior a ele, não só ao começo.
        await ReadAsync(await TriggerAsync(team.Family, team.PatientId, NewEmergency()));
        var draft = NewEmergency();
        draft["closed"] = new JsonObject { ["outcome"] = outcome, ["at"] = _clock.Now.AddMinutes(minutes) };

        var sent = await ReadAsync(await TriggerAsync(team.Owner, team.PatientId, draft));

        Assert.Equal(draft["id"]!.GetValue<Guid>(), Id(sent));
        Assert.Equal(outcome, sent["closed"]!["outcome"]!.GetValue<string>());
        Assert.Equal(active, (await GetActiveAsync(team.Owner, team.PatientId)).StatusCode);
    }

    [Fact]
    public async Task Who_started_a_shift_after_the_trigger_can_answer_and_close()
    {
        var (team, id) = await TriggeredByCaregiverAsync();
        var (next, _) = await AddNewMemberAsync(team.PatientId, Role.Caregiver);
        await ReadAsync(await StartShiftAsync(next, team.PatientId, NewStart()));

        var seen = await ReadAsync(await GetActiveAsync(next, team.PatientId));
        var answered = await ReadAsync(await RespondAsync(next, team.PatientId, id, "coming"));

        Assert.True(seen["canRespond"]!.GetValue<bool>());
        Assert.True(answered["canClose"]!.GetValue<bool>());
        await ReadAsync(await CloseEmergencyAsync(next, team.PatientId, id, "resolved"));
    }

    [Fact]
    public async Task Response_from_a_fast_clock_does_not_silence_the_next_ring()
    {
        var (team, id) = await TriggeredByCaregiverAsync();
        var answered = await ReadAsync(await team.Owner.PostAsJsonAsync(
            Route(team.PatientId, $"emergencies/{id}/responses"),
            new { action = "seen", at = _clock.Now.AddMinutes(4) }, Cancellation));
        _clock.Now = _clock.Now.AddMinutes(1);

        var joined = await ReadAsync(await TriggerAsync(team.Family, team.PatientId, NewEmergency()));

        Assert.False(answered["ringing"]!.GetValue<bool>());
        Assert.True(joined["ringing"]!.GetValue<bool>());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task First_who_triggered_cannot_mark_as_mistake_what_another_also_asked(bool byResend)
    {
        var team = await TeamAsync();
        var draft = NewEmergency();
        var id = Id(await ReadAsync(await TriggerAsync(team.Caregiver, team.PatientId, draft)));
        await ReadAsync(await TriggerAsync(team.Family, team.PatientId, NewEmergency()));
        draft["closed"] = new JsonObject { ["outcome"] = "mistake" };

        var active = await ReadAsync(byResend
            ? await TriggerAsync(team.Caregiver, team.PatientId, draft)
            : await CloseEmergencyAsync(team.Caregiver, team.PatientId, id, "mistake"));

        Assert.Null(active["closed"]);
        Assert.False(active["canMarkMistake"]!.GetValue<bool>());
        // O responsável encerra assim mesmo.
        var closed = await ReadAsync(await CloseEmergencyAsync(team.Owner, team.PatientId, id, "mistake"));
        Assert.Equal("mistake", closed["closed"]!["outcome"]!.GetValue<string>());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Closure_made_before_the_last_ring_does_not_end_it(bool byResend)
    {
        var team = await TeamAsync();
        var draft = NewEmergency();
        var id = Id(await ReadAsync(await TriggerAsync(team.Owner, team.PatientId, draft)));
        var closedAt = _clock.Now.AddMinutes(1);
        _clock.Now = _clock.Now.AddMinutes(3);
        await ReadAsync(await TriggerAsync(team.Family, team.PatientId, NewEmergency()));
        draft["closed"] = new JsonObject { ["outcome"] = "resolved", ["at"] = closedAt };

        var active = await ReadAsync(byResend
            ? await TriggerAsync(team.Owner, team.PatientId, draft)
            : await team.Owner.PostAsJsonAsync(
                Route(team.PatientId, $"emergencies/{id}/close"), new { outcome = "resolved", at = closedAt },
                Cancellation));

        Assert.Equal(id, Id(active));
        Assert.Null(active["closed"]);
    }
}
