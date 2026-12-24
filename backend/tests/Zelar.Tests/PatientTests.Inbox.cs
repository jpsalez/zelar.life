using System.Net.Http.Json;
using System.Text.Json.Nodes;
using Zelar.Api.Modules.Team;

namespace Zelar.Tests;

/// <summary>Caixa de entrada: quem recebe cada aviso e como ele sai.</summary>
public sealed partial class PatientTests
{
    private const string Inbox = "/api/v1/inbox";

    [Fact]
    public async Task C6_Medicacao_nao_dada_destinatarios()
    {
        var team = await TeamAsync();
        var dose = NewDose(await MedicationTaskAsync(team.Owner, team.PatientId), "notDone");
        dose["reason"] = "Recusou porque segredo";

        await ReadAsync(await PostRecordAsync(team.Caregiver, team.PatientId, dose));

        var item = Assert.Single(await InboxAsync(team.Owner), item => Text(item, "kind") == "medication_missed");
        Assert.Equal("Losartana 50 mg", Text(item, "detail"));
        Assert.DoesNotContain("segredo", item.ToJsonString());
        Assert.Empty(await NoticeKindsAsync(team.Family));
        Assert.DoesNotContain("medication_missed", await NoticeKindsAsync(team.Caregiver));
    }

    [Fact]
    public async Task C6_Ocorrencia_destinatarios()
    {
        var team = await TeamAsync();

        await ReadAsync(await PostRecordAsync(team.Caregiver, team.PatientId, NewRecord("incident")));

        Assert.Equal(["incident"], await NoticeKindsAsync(team.Owner));
        Assert.Equal(["incident"], await NoticeKindsAsync(team.Family));
        Assert.Empty(await NoticeKindsAsync(team.Caregiver));
    }

    [Fact]
    public async Task C6_Mudanca_de_medicacao_destinatarios()
    {
        var team = await TeamAsync();

        await AddItemAsync(team.Owner, team.PatientId, "medications", NewMedication());

        Assert.Equal(["medication_changed"], await NoticeKindsAsync(team.Caregiver));
        Assert.Empty(await NoticeKindsAsync(team.Owner));
        Assert.Empty(await NoticeKindsAsync(team.Family));
    }

    [Fact]
    public async Task C6_Plano_alterado_destinatarios()
    {
        var team = await TeamAsync();
        var (responsible, _) = await AddNewMemberAsync(team.PatientId, Role.Responsible);

        await AddItemAsync(team.Owner, team.PatientId, "routines", NewRoutine("bath"));

        Assert.Equal(["plan_changed"], await NoticeKindsAsync(responsible));
        Assert.Equal(["plan_changed"], await NoticeKindsAsync(team.Caregiver));
        Assert.Empty(await NoticeKindsAsync(team.Family));
    }

    [Fact]
    public async Task C6_Plantao_escalado_destinatarios()
    {
        var team = await TeamAsync();
        var shift = await ScheduleAsync(
            team.Owner, team.PatientId, NewShift(team.CaregiverId, Local(3, 8), Local(3, 16)));
        var item = Assert.Single(await InboxAsync(team.Caregiver));
        Assert.Equal("shift_assigned", Text(item, "kind"));
        Assert.Equal("""["confirm_shift","decline_shift"]""", item["actions"]!.ToJsonString());

        await ReadAsync(await ConfirmAsync(team.Caregiver, team.PatientId, shift));

        Assert.Empty(await NoticeKindsAsync(team.Caregiver));
        Assert.Empty(await NoticeKindsAsync(team.Owner));
    }

    [Fact]
    public async Task C6_Prontificacao_e_resultado_destinatarios()
    {
        var team = await TeamAsync();
        await ReadAsync(await VolunteerAsync(team.Caregiver, team.PatientId, NewRequest(Local(5, 8), Local(5, 16))));
        var pending = Assert.Single(await InboxAsync(team.Owner));
        Assert.Equal("volunteer_requested", Text(pending, "kind"));

        var approved = await ActAsync(team.Owner, pending, "approve");

        Assert.StartsWith("Você aprovou às ", Text(approved, "outcome"));
        Assert.False(approved["pending"]!.GetValue<bool>());
        Assert.Equal(["request_answered"], await NoticeKindsAsync(team.Caregiver));
    }

    [Fact]
    public async Task C6_Convite_respondido_e_equipe_destinatarios()
    {
        var team = await TeamAsync();
        var invitation = await InviteAsync(team.Owner, team.PatientId);
        var (responsible, _) = await AddNewMemberAsync(team.PatientId, Role.Responsible);
        var (joiner, joinerId) = await SignUpAsync();

        await ReadAsync(await AcceptAsync(joiner, invitation));
        Assert.Equal(["request_answered"], await NoticeKindsAsync(responsible));
        Assert.Equal(["family_joined"], await NoticeKindsAsync(team.Family));
        Assert.Empty(await NoticeKindsAsync(team.Caregiver));

        await ReadAsync(await team.Owner.DeleteAsync(Route(team.PatientId, $"members/{joinerId}"), Cancellation));
        Assert.Equal(["family_changed", "family_joined"], await NoticeKindsAsync(team.Family));
    }

    private sealed record Team(
        HttpClient Owner, Guid OwnerId, Guid PatientId, HttpClient Caregiver, Guid CaregiverId, HttpClient Family);

    private async Task<Team> TeamAsync()
    {
        var (owner, ownerId) = await SignUpAsync();
        var patientId = await CreatePatientAsync(owner);
        var (caregiver, caregiverId) = await AddNewMemberAsync(patientId, Role.Caregiver);
        var (family, _) = await AddNewMemberAsync(patientId, Role.Family);
        return new(owner, ownerId, patientId, caregiver, caregiverId, family);
    }

    private static async Task<JsonNode[]> InboxAsync(HttpClient client) =>
        [.. (await GetAsync(client, Inbox)).AsArray().Select(item => item!)];

    private static async Task<string[]> NoticeKindsAsync(HttpClient client) =>
        [.. (await InboxAsync(client)).Select(item => Text(item, "kind")).Order(StringComparer.Ordinal)];

    private static Task<HttpResponseMessage> PostActionAsync(
        HttpClient client, JsonNode item, string action, string? text = null) =>
        client.PostAsJsonAsync($"{Inbox}/{Id(item)}/actions", new { action, text }, Cancellation);

    private static async Task<JsonNode> ActAsync(
        HttpClient client, JsonNode item, string action, string? text = null) =>
        await ReadAsync(await PostActionAsync(client, item, action, text));

    private static Task<HttpResponseMessage> UndoActionAsync(HttpClient client, JsonNode item) =>
        client.PostAsync($"{Inbox}/{Id(item)}/undo", null, Cancellation);
}
