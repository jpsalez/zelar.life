using System.Net;
using System.Text.Json.Nodes;
using Zelar.Api.Modules.Team;

namespace Zelar.Tests;

/// <summary>Confirmar e cancelar: quem, até quando e sobre qual estado.</summary>
public sealed partial class PatientTests
{
    [Fact]
    public async Task C2_3_Versao_velha_do_plano_nao_grava_por_cima()
    {
        var team = await TeamAsync();
        var item = await AddItemAsync(team.Owner, team.PatientId, "medications", NewMedication());
        var card = await ProposeAsync(
            team.Owner, team.PatientId, "propose_plan_change",
            PlanInput("update", item["id"]!.GetValue<string>(), new { strength = "100 mg" }));
        await ReadAsync(await PutItemAsync(
            team.Owner, team.PatientId, "medications", item, NewMedication(strength: "25 mg")));
        var before = await DomainStateAsync();

        await AssertErrorAsync(
            await ConfirmProposalAsync(team.Owner, team.PatientId, card), HttpStatusCode.Conflict, "conflict");

        Assert.Equal(before, await DomainStateAsync());
    }

    [Fact]
    public async Task C8_3_Proposta_vale_24_horas_e_o_trabalho_a_apaga()
    {
        var team = await TeamAsync();
        var card = await ProposeMemoryAsync(team.Owner, team.PatientId);
        await LaterAsync(TimeSpan.FromHours(24), team.Owner);
        var before = await DomainStateAsync();

        await AssertErrorAsync(
            await ConfirmProposalAsync(team.Owner, team.PatientId, card), HttpStatusCode.Conflict, "action_expired");
        Assert.Equal(before, await DomainStateAsync());

        await RunJobsAsync();
        Assert.Equal(0, await CountPendingActionsAsync());
        await AssertErrorAsync(
            await ConfirmProposalAsync(team.Owner, team.PatientId, card), HttpStatusCode.Conflict, "action_expired");
    }

    [Theory]
    [InlineData("role", HttpStatusCode.Forbidden, "forbidden")]
    [InlineData("member", HttpStatusCode.NotFound, "not_found")]
    [InlineData("consent", HttpStatusCode.Conflict, "consent_required")]
    [InlineData("ai_consent", HttpStatusCode.Conflict, "ai_consent_required")]
    public async Task C1_3_Permissao_e_consentimento_sao_conferidos_de_novo_na_confirmacao(
        string lost, HttpStatusCode status, string code)
    {
        var team = await TeamAsync();
        var (second, secondId) = await AddNewMemberAsync(team.PatientId, Role.Responsible);
        var card = await ProposeMemoryAsync(second, team.PatientId);
        var change = lost switch
        {
            "role" => await ChangeRolesAsync(team.Owner, team.PatientId, secondId, "family"),
            "member" => await team.Owner.DeleteAsync(
                Route(team.PatientId, $"members/{secondId}"), Cancellation),
            "consent" => await team.Owner.PostAsync(
                $"{Route(team.PatientId, "consent")}/revoke", null, Cancellation),
            _ => await team.Owner.PatchAsJsonAsync(
                Route(team.PatientId, "consent"), new { aiProcessing = false, photos = false }, Cancellation),
        };
        Assert.True(change.IsSuccessStatusCode);
        var before = await DomainStateAsync();

        await AssertErrorAsync(await ConfirmProposalAsync(second, team.PatientId, card), status, code);

        Assert.Equal(before, await DomainStateAsync());
    }

    [Fact]
    public async Task C8_7_So_quem_recebeu_a_proposta_confirma_ou_cancela()
    {
        var team = await TeamAsync();
        var (second, _) = await AddNewMemberAsync(team.PatientId, Role.Responsible);
        var (outsider, _) = await SignUpAsync();
        var card = await ProposeMemoryAsync(team.Owner, team.PatientId);

        foreach (var client in (HttpClient[])[second, outsider])
        {
            await AssertErrorAsync(
                await ConfirmProposalAsync(client, team.PatientId, card), HttpStatusCode.NotFound, "not_found");
            await AssertErrorAsync(
                await CancelProposalAsync(client, team.PatientId, card), HttpStatusCode.NotFound, "not_found");
        }

        Assert.Equal(1, await CountPendingActionsAsync());
    }

    [Fact]
    public async Task C8_3_Cancelada_nao_grava_e_confirmada_nao_se_cancela()
    {
        var team = await TeamAsync();
        var cancelled = await ProposeMemoryAsync(team.Owner, team.PatientId);
        var before = await DomainStateAsync();

        var answer = await ReadAsync(await CancelProposalAsync(team.Owner, team.PatientId, cancelled));
        await ReadAsync(await CancelProposalAsync(team.Owner, team.PatientId, cancelled));

        Assert.Equal("cancelled", Text(answer, "resolved"));
        await AssertErrorAsync(
            await ConfirmProposalAsync(team.Owner, team.PatientId, cancelled), HttpStatusCode.Conflict, "conflict");
        Assert.Equal(before, await DomainStateAsync());
        var confirmed = await ProposeMemoryAsync(team.Owner, team.PatientId);
        await ReadAsync(await ConfirmProposalAsync(team.Owner, team.PatientId, confirmed));
        await AssertErrorAsync(
            await CancelProposalAsync(team.Owner, team.PatientId, confirmed), HttpStatusCode.Conflict, "conflict");
    }

    [Fact]
    public async Task C8_3_Duas_confirmacoes_ao_mesmo_tempo_gravam_uma_vez()
    {
        var team = await TeamAsync();
        var card = await ProposeAsync(
            team.Owner, team.PatientId, "propose_plan_change", PlanInput("create", fields: NewRemedyFields()));

        var responses = await Task.WhenAll(
            ConfirmProposalAsync(team.Owner, team.PatientId, card),
            ConfirmProposalAsync(team.Owner, team.PatientId, card));

        Assert.All(responses, response => Assert.True(response.IsSuccessStatusCode));
        Assert.Single(await PlanItemsAsync(team.Owner, team.PatientId));
        Assert.Single(await ActionsAsync(team.Owner, team.PatientId));
    }

    [Fact]
    public async Task C8_6_Jeito_dela_alterado_depois_da_proposta_nao_e_sobrescrito()
    {
        var team = await TeamAsync();
        var card = await ProposeMemoryAsync(team.Owner, team.PatientId);
        await ReadAsync(await PutMemoryAsync(team.Owner, team.PatientId, "Prefere silêncio.", 0));

        await AssertErrorAsync(
            await ConfirmProposalAsync(team.Owner, team.PatientId, card), HttpStatusCode.Conflict, "conflict");

        Assert.Equal("Prefere silêncio.", Text(await MemoryAsync(team.Owner, team.PatientId), "text"));
    }

    [Fact]
    public async Task C8_7_Exportacao_leva_so_a_proposta_de_quem_exporta()
    {
        var team = await TeamAsync();
        var (second, _) = await AddNewMemberAsync(team.PatientId, Role.Responsible);
        await ProposeMemoryAsync(team.Owner, team.PatientId);

        var mine = await GetAsync(team.Owner, Route(team.PatientId, "export"));
        var theirs = await GetAsync(second, Route(team.PatientId, "export"));

        Assert.Equal("propose_memory_change", Text(Assert.Single(mine["proposals"]!.AsArray())!, "tool"));
        Assert.Empty(theirs["proposals"]!.AsArray());
    }

    private Task<JsonNode> ProposeMemoryAsync(HttpClient client, Guid patientId) =>
        ProposeAsync(client, patientId, "propose_memory_change", new { newText = "Gosta de chá." });
}
