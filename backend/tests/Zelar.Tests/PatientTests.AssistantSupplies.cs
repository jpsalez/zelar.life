using System.Net;
using System.Text.Json.Nodes;

namespace Zelar.Tests;

/// <summary>A Reposição pelo assistente: consulta, grava com desfazer e propõe a remoção (contrato 8).</summary>
public sealed partial class PatientTests
{
    [Fact]
    public async Task C8_1_Consulta_a_reposicao_sem_gravar()
    {
        var team = await TeamAsync();
        var supply = await ReadAsync(await PostSupplyAsync(team.Caregiver, team.PatientId, NewSupply(urgent: true)));
        await ReadAsync(await SupplyStepAsync(team.Family, team.PatientId, supply, "claim"));
        var otherPatientId = await CreatePatientAsync(team.Owner);
        await ReadAsync(await PostSupplyAsync(team.Owner, otherPatientId, NewSupply("Soro")));
        var before = await SupplyRowsAsync();

        var run = await RunToolAsync(team.Owner, team.PatientId, "get_supplies", new { });

        Assert.False(run.IsError, run.Result);
        var listed = Assert.Single(JsonNode.Parse(run.Result)!["items"]!.AsArray())!;
        Assert.Equal((Id(supply), "Fralda G", "claimed"), (Id(listed), Text(listed, "title"), Text(listed, "status")));
        Assert.True(listed["urgent"]!.GetValue<bool>());
        Assert.NotEmpty(Text(listed, "claimedBy"));
        Assert.Equal("/reposicao", Text(run.Reply["action"]!["source"]!, "to"));
        Assert.Equal(before, await SupplyRowsAsync());
    }

    [Fact]
    public async Task C8_2_Assistente_poe_o_item_na_lista_e_desfaz()
    {
        var team = await TeamAsync();

        var run = await RunToolAsync(
            team.Caregiver, team.PatientId, "add_supply",
            new { title = "Fralda G", quantity = "2 pacotes", notes = "", urgent = true });

        Assert.False(run.IsError, run.Result);
        var card = Assert.Single(run.Reply["saved"]!.AsArray())!;
        Assert.Equal(("supply", "Fralda G"), (Text(card, "kind"), Text(card, "title")));
        Assert.Equal("Pedido na Reposição · 2 pacotes · urgente", Text(card, "detail"));
        var supply = Assert.Single(await SuppliesAsync(team.Owner, team.PatientId));
        Assert.Equal(("assistant", team.CaregiverId), (Text(supply["createdBy"]!, "via"), Id(supply["createdBy"]!)));
        Assert.Equal(["supply_item"], await NoticeKindsAsync(team.Owner));
        var action = Assert.Single(await ActionsAsync(team.Owner, team.PatientId));
        Assert.Equal(
            ("add_supply", 2, "ShoppingItem"),
            (Text(action, "tool"), action["level"]!.GetValue<int>(), Text(action, "entityType")));
        Assert.Equal(1, await CountAuditAsync("ShoppingItem", "create"));

        await ReadAsync(await UndoMessageAsync(team.Caregiver, team.PatientId, Id(run.Reply)));
        await ReadAsync(await UndoMessageAsync(team.Caregiver, team.PatientId, Id(run.Reply)));

        Assert.Empty(await SuppliesAsync(team.Owner, team.PatientId));
        Assert.Empty(await NoticeKindsAsync(team.Owner));
        Assert.Contains("\"status\": \"open\"", Assert.Single(await AuditBeforeAsync("undo")));
    }

    [Fact]
    public async Task C8_2_Desfazer_nao_tira_o_item_que_outro_ja_assumiu()
    {
        var team = await TeamAsync();
        var run = await RunToolAsync(
            team.Caregiver, team.PatientId, "add_supply",
            new { title = "Fralda G", quantity = "", notes = "", urgent = false });
        var supply = Assert.Single(await SuppliesAsync(team.Owner, team.PatientId));
        await ReadAsync(await SupplyStepAsync(team.Family, team.PatientId, supply, "claim"));

        await AssertErrorAsync(
            await UndoMessageAsync(team.Caregiver, team.PatientId, Id(run.Reply)),
            HttpStatusCode.Conflict, "conflict");

        Assert.Equal("claimed", Text(Assert.Single(await SuppliesAsync(team.Owner, team.PatientId)), "status"));
        Assert.Empty(await AuditBeforeAsync("undo"));
    }

    [Fact]
    public async Task C8_2_Item_repetido_pelo_assistente_nao_duplica()
    {
        var team = await TeamAsync();
        await ReadAsync(await PostSupplyAsync(team.Owner, team.PatientId, NewSupply()));
        var same = new { title = "fralda g", quantity = "", notes = "", urgent = false };

        var repeated = await RunToolAsync(team.Caregiver, team.PatientId, "add_supply", same);
        var merged = await RunToolAsync(team.Caregiver, team.PatientId, "add_supply", same with { urgent = true });

        Assert.True(repeated.IsError);
        Assert.Equal("Fralda G já está na Reposição.", repeated.Result);
        Assert.Null(repeated.Reply["saved"]);
        Assert.Contains("Já estava na Reposição", Text(Assert.Single(merged.Reply["saved"]!.AsArray())!, "detail"));
        var supply = Assert.Single(await SuppliesAsync(team.Owner, team.PatientId));
        Assert.Equal(("form", true), (Text(supply["createdBy"]!, "via"), supply["urgent"]!.GetValue<bool>()));
        // O que foi juntado ao item de outra pessoa não se desfaz por aqui.
        await AssertErrorAsync(
            await UndoMessageAsync(team.Caregiver, team.PatientId, Id(merged.Reply)),
            HttpStatusCode.Conflict, "conflict");
        Assert.True(Assert.Single(await SuppliesAsync(team.Owner, team.PatientId))["urgent"]!.GetValue<bool>());
    }

    [Fact]
    public async Task C8_2_Assistente_assume_e_conclui_com_desfazer()
    {
        var team = await TeamAsync();
        var supply = await ReadAsync(await PostSupplyAsync(team.Owner, team.PatientId, NewSupply()));
        var input = new { itemId = Id(supply) };

        var claim = await RunToolAsync(team.Caregiver, team.PatientId, "claim_supply", input);
        var again = await RunToolAsync(team.Caregiver, team.PatientId, "claim_supply", input);
        var taken = await RunToolAsync(team.Family, team.PatientId, "claim_supply", input);

        Assert.Equal("Você vai comprar", Text(Assert.Single(claim.Reply["saved"]!.AsArray())!, "detail"));
        Assert.True(again.IsError);
        Assert.EndsWith(" já assumiu.", taken.Result);
        var claimed = Assert.Single(await SuppliesAsync(team.Owner, team.PatientId));
        Assert.Equal(team.CaregiverId, Id(claimed["claimedBy"]!));

        var done = await RunToolAsync(team.Caregiver, team.PatientId, "complete_supply", input);
        Assert.Equal("Chegou", Text(Assert.Single(done.Reply["saved"]!.AsArray())!, "detail"));
        // O "eu compro" não volta enquanto o "chegou" valer.
        await AssertErrorAsync(
            await UndoMessageAsync(team.Caregiver, team.PatientId, Id(claim.Reply)),
            HttpStatusCode.Conflict, "conflict");

        // Pelo assistente o prazo é o da ação dele, não o minuto da tela.
        await LaterAsync(TimeSpan.FromMinutes(10), team.Caregiver);
        await ReadAsync(await UndoMessageAsync(team.Caregiver, team.PatientId, Id(done.Reply)));
        Assert.Equal("claimed", Text(Assert.Single(await SuppliesAsync(team.Owner, team.PatientId)), "status"));
        await ReadAsync(await UndoMessageAsync(team.Caregiver, team.PatientId, Id(claim.Reply)));
        Assert.Equal("open", Text(Assert.Single(await SuppliesAsync(team.Owner, team.PatientId)), "status"));
        Assert.Equal(2, (await ActionsAsync(team.Owner, team.PatientId)).Length);
    }

    [Fact]
    public async Task C8_3_Remocao_so_vale_confirmada_por_quem_pode()
    {
        var team = await TeamAsync();
        var supply = await ReadAsync(await PostSupplyAsync(team.Family, team.PatientId, NewSupply(urgent: true)));
        var input = new { itemId = Id(supply) };
        var before = await DomainStateAsync();

        var refused = await ProposeAsync(team.Caregiver, team.PatientId, "propose_supply_removal", input);
        var card = await ProposeAsync(team.Family, team.PatientId, "propose_supply_removal", input);

        Assert.Equal("no-permission", Text(refused, "kind"));
        Assert.Equal(
            ("confirm", "Remover da Reposição", "Fralda G · urgente", "Fora da lista"),
            (Text(card, "kind"), Text(card["change"]!, "title"), Text(card["change"]!, "before"),
                Text(card["change"]!, "after")));
        Assert.Equal(before, await DomainStateAsync());

        await ReadAsync(await ConfirmProposalAsync(team.Family, team.PatientId, card));
        await ReadAsync(await ConfirmProposalAsync(team.Family, team.PatientId, card));

        Assert.Empty(await SuppliesAsync(team.Owner, team.PatientId));
        Assert.Empty(await NoticeKindsAsync(team.Owner));
        var action = Assert.Single(await ActionsAsync(team.Owner, team.PatientId));
        Assert.Equal(("propose_supply_removal", 3), (Text(action, "tool"), action["level"]!.GetValue<int>()));
        Assert.Equal(1, await CountAuditAsync("ShoppingItem", "delete"));
    }

    [Fact]
    public async Task C8_3_Remocao_recusada_se_o_item_mudou_desde_a_proposta()
    {
        var team = await TeamAsync();
        var supply = await ReadAsync(await PostSupplyAsync(team.Owner, team.PatientId, NewSupply()));
        var arrived = await ReadAsync(await PostSupplyAsync(team.Owner, team.PatientId, NewSupply("Luvas")));
        var card = await ProposeAsync(
            team.Owner, team.PatientId, "propose_supply_removal", new { itemId = Id(supply) });
        await ReadAsync(await SupplyStepAsync(team.Caregiver, team.PatientId, supply, "claim"));
        await ReadAsync(await SupplyStepAsync(team.Caregiver, team.PatientId, arrived, "complete"));

        await AssertErrorAsync(
            await ConfirmProposalAsync(team.Owner, team.PatientId, card), HttpStatusCode.Conflict, "conflict");
        var closed = await RunToolAsync(
            team.Owner, team.PatientId, "propose_supply_removal", new { itemId = Id(arrived) });

        Assert.True(closed.IsError);
        Assert.Equal("claimed", Text((await SuppliesAsync(team.Owner, team.PatientId))[0], "status"));
    }

    /// <summary>As linhas da Reposição, de todos os pacientes, como estão no banco.</summary>
    private async Task<string> SupplyRowsAsync() =>
        (await DomainStateAsync()).Split('\n')
            .Single(line => line.StartsWith("ShoppingItems:", StringComparison.Ordinal));
}
