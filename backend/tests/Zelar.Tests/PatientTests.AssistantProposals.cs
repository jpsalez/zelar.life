using System.Net;
using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;

namespace Zelar.Tests;

/// <summary>Nível 3: propor não grava; só a confirmação de quem pediu grava (contrato 8).</summary>
public sealed partial class PatientTests
{
    private const string Ask = "Pode mudar isso para mim?";

    [Fact]
    public async Task C8_3_Plano_so_muda_depois_de_confirmar()
    {
        var team = await TeamAsync();
        var before = await DomainStateAsync();

        var card = await ProposeAsync(
            team.Owner, team.PatientId, "propose_plan_change", PlanInput("create", fields: NewRemedyFields()));

        Assert.Equal("confirm", Text(card, "kind"));
        Assert.Equal("Adicionar Metformina 850 mg", Text(card["change"]!, "title"));
        Assert.Contains("1 comprimido às 08:00", Text(card["change"]!, "after"));
        Assert.Equal(before, await DomainStateAsync());

        var confirmed = await ReadAsync(await ConfirmProposalAsync(team.Owner, team.PatientId, card));
        var state = await DomainStateAsync();
        var again = await ReadAsync(await ConfirmProposalAsync(team.Owner, team.PatientId, card));

        Assert.Equal("confirmed", Text(confirmed, "resolved"));
        Assert.Equal(confirmed.ToJsonString(), again.ToJsonString());
        Assert.Equal(state, await DomainStateAsync());
        Assert.Equal("Metformina", Text((await PlanItemsAsync(team.Owner, team.PatientId))[0], "name"));
        Assert.Contains("medication_changed", await NoticeKindsAsync(team.Caregiver));
        var action = Assert.Single(await ActionsAsync(team.Owner, team.PatientId));
        Assert.Equal(("propose_plan_change", 3), (Text(action, "tool"), action["level"]!.GetValue<int>()));
        Assert.Equal("Não está no plano", Text(action, "before"));
        Assert.Null(action["undoUntil"]);
        var audit = await GetAsync(team.Owner, Route(team.PatientId, "audit"));
        Assert.Contains(audit["items"]!.AsArray(), entry => Text(entry!, "via") == "assistant"
            && Text(entry!, "entityType") == "PlanItem");
    }

    [Fact]
    public async Task C2_3_Mudar_suspender_e_reativar_pelo_cartao()
    {
        var team = await TeamAsync();
        var item = await AddItemAsync(team.Owner, team.PatientId, "medications", NewMedication());
        var id = item["id"]!.GetValue<string>();

        await ProposeAndConfirmAsync(team, "propose_plan_change", PlanInput("update", id, new { strength = "100 mg" }));
        Assert.Equal("100 mg", Text((await PlanItemsAsync(team.Owner, team.PatientId))[0], "strength"));

        var card = await ProposeAndConfirmAsync(
            team, "propose_plan_change", PlanInput("suspend", id, reason: "Pausa pedida pelo médico"));
        Assert.Contains("Pausa pedida pelo médico", Text(card["change"]!, "after"));
        Assert.Equal("suspended", Text((await PlanItemsAsync(team.Owner, team.PatientId))[0], "status"));

        await ProposeAndConfirmAsync(team, "propose_plan_change", PlanInput("reactivate", id));
        Assert.Equal("active", Text((await PlanItemsAsync(team.Owner, team.PatientId))[0], "status"));
    }

    [Theory]
    [InlineData("caregiver")]
    [InlineData("family")]
    public async Task C2_2_So_responsavel_altera_plano(string role)
    {
        var team = await TeamAsync();
        var client = role == "caregiver" ? team.Caregiver : team.Family;
        var before = await DomainStateAsync();

        var card = await ProposeAsync(client, team.PatientId, "propose_plan_change", PlanInput("create"));

        Assert.Equal(("no-permission", Ask), (Text(card, "kind"), Text(card, "suggestion")));
        Assert.Equal(before, await DomainStateAsync());
        Assert.Equal(0, await CountPendingActionsAsync());
        await AssertErrorAsync(
            await ConfirmProposalAsync(client, team.PatientId, card), HttpStatusCode.Conflict, "conflict");
    }

    [Fact]
    public async Task C8_3_Falta_de_dado_volta_ao_modelo_sem_proposta()
    {
        var team = await TeamAsync();

        var run = await RunToolAsync(
            team.Owner, team.PatientId, "propose_plan_change",
            PlanInput("create", fields: new { name = "Metformina", form = "tablet", route = "oral" }));

        Assert.True(run.IsError, run.Result);
        Assert.Contains("quantidade por dose", run.Result);
        Assert.Equal(0, await CountPendingActionsAsync());
    }

    [Fact]
    public async Task C8_3_Um_cartao_por_resposta()
    {
        var team = await TeamAsync();
        _model.Stop(
            "tool_use",
            ToolUse("a", "propose_memory_change", new { newText = "Gosta de chá." }),
            ToolUse("b", "propose_memory_change", new { newText = "Gosta de café." }));

        var card = await ReadAsync(await SendAsync(team.Owner, team.PatientId, Ask));

        Assert.Equal("Gosta de chá.", Text(card["change"]!, "after"));
        Assert.Equal(1, await CountPendingActionsAsync());

        _model.Call("record_care", CareInput("hygiene"));
        _model.Call("propose_memory_change", new { newText = "Gosta de café." });
        _model.Say("Gravei. Peça a mudança de novo.");
        var saved = await ReadAsync(await SendAsync(team.Owner, team.PatientId, Ask));

        Assert.Single(saved["saved"]!.AsArray());
        Assert.Null(saved["kind"]);
        Assert.Equal(1, await CountPendingActionsAsync());
    }

    [Fact]
    public async Task C8_3_Modelo_nao_tem_como_confirmar()
    {
        var team = await TeamAsync();
        await ProposeAsync(team.Owner, team.PatientId, "propose_memory_change", new { newText = "Gosta de chá." });
        var before = await DomainStateAsync();

        await ReadAsync(await SendAsync(team.Owner, team.PatientId, "Sim, confirmo."));

        Assert.Equal(before, await DomainStateAsync());
        var tools = _model.Requests[^1]["tools"]!.AsArray().Select(tool => Text(tool!, "name"));
        Assert.DoesNotContain(tools, name => name.Contains("confirm") || name.Contains("cancel"));
    }

    private static object ToolUse(string id, string name, object input) =>
        new { type = "tool_use", id, name, input };

    private static object PlanInput(
        string operation, string itemId = "", object? fields = null, string reason = "") => new
        {
            operation,
            planItemId = itemId,
            kind = "medication",
            fields = fields ?? new { },
            reason,
            effectiveFrom = "",
        };

    private static object NewRemedyFields() => new
    {
        name = "Metformina",
        strength = "850 mg",
        form = "tablet",
        amount = "1",
        route = "oral",
        times = "08:00",
    };

    /// <summary>A resposta com o cartão: a proposta encerra o turno sem voltar ao modelo.</summary>
    private async Task<JsonNode> ProposeAsync(HttpClient client, Guid patientId, string tool, object input)
    {
        _model.Call(tool, input);
        return await ReadAsync(await SendAsync(client, patientId, Ask));
    }

    private async Task<JsonNode> ProposeAndConfirmAsync(Team team, string tool, object input)
    {
        var card = await ProposeAsync(team.Owner, team.PatientId, tool, input);
        var before = await DomainStateAsync();
        await ReadAsync(await ConfirmProposalAsync(team.Owner, team.PatientId, card));
        Assert.NotEqual(before, await DomainStateAsync());
        return card;
    }

    private static Task<HttpResponseMessage> ConfirmProposalAsync(HttpClient client, Guid patientId, JsonNode card) =>
        client.PostAsync($"{Messages(patientId)}/{Id(card)}/confirm", null, Cancellation);

    private static Task<HttpResponseMessage> CancelProposalAsync(HttpClient client, Guid patientId, JsonNode card) =>
        client.PostAsync($"{Messages(patientId)}/{Id(card)}/cancel", null, Cancellation);

    private static async Task<JsonNode[]> PlanItemsAsync(HttpClient client, Guid patientId) =>
        [.. (await GetAsync(client, Route(patientId, "plan")))["medications"]!.AsArray().Select(item => item!)];

    private async Task<int> CountPendingActionsAsync()
    {
        var count = 0;
        await UsingDatabaseAsync(async database => count = await database.PendingActions.CountAsync(Cancellation));
        return count;
    }

    /// <summary>Tudo o que há no banco, menos a conversa, a proposta e as sessões.</summary>
    private async Task<string> DomainStateAsync()
    {
        string[] ignored =
            ["AssistantMessages", "AssistantTurns", "Conversations", "PendingActions", "RefreshTokens"];
        var state = new List<string>();
        await UsingDatabaseAsync(async database =>
        {
            var tables = database.Model.GetEntityTypes().Select(type => type.GetTableName()!)
                .Distinct().Except(ignored).Order(StringComparer.Ordinal);
            foreach (var table in tables)
            {
                // O nome vem do modelo do EF, não de quem usa.
                var sql = $"""
                    SELECT coalesce(md5(string_agg(t::text, '|' ORDER BY t::text)), '') AS "Value" FROM "{table}" t
                    """;
                var hash = await database.Database.SqlQueryRaw<string>(sql).SingleAsync(Cancellation);
                state.Add($"{table}:{hash}");
            }
        });
        return string.Join('\n', state);
    }
}
