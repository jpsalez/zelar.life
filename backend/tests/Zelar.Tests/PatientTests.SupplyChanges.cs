using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using Zelar.Api.Modules.Team;

namespace Zelar.Tests;

/// <summary>Editar, remover, soltar e desfazer na Reposição (08-reposicao, regras 7 e 8).</summary>
public sealed partial class PatientTests
{
    [Fact]
    public async Task C4_1_So_autor_e_responsavel_editam_e_removem()
    {
        var team = await TeamAsync();
        var (otherCaregiver, _) = await AddNewMemberAsync(team.PatientId, Role.Caregiver);
        var supply = await ReadAsync(await PostSupplyAsync(team.Caregiver, team.PatientId, NewSupply()));

        foreach (var client in new[] { team.Family, otherCaregiver })
        {
            await AssertErrorAsync(
                await PutSupplyAsync(client, team.PatientId, supply, "Fralda M"),
                HttpStatusCode.Forbidden, "forbidden");
            await AssertErrorAsync(
                await DeleteSupplyAsync(client, team.PatientId, supply), HttpStatusCode.Forbidden, "forbidden");
        }

        var byAuthor = await ReadAsync(await PutSupplyAsync(team.Caregiver, team.PatientId, supply, "Fralda M"));
        var byOwner = await ReadAsync(await PutSupplyAsync(team.Owner, team.PatientId, byAuthor, "Fralda XG"));
        Assert.Equal("Fralda XG", Text(byOwner, "title"));
        Assert.Equal(
            HttpStatusCode.NoContent, (await DeleteSupplyAsync(team.Owner, team.PatientId, supply)).StatusCode);
        Assert.Equal(
            HttpStatusCode.NoContent, (await DeleteSupplyAsync(team.Caregiver, team.PatientId, supply)).StatusCode);
        Assert.Empty(await SuppliesAsync(team.Family, team.PatientId));
        Assert.Equal(1, await CountAuditAsync("ShoppingItem", "delete"));
        await AssertErrorAsync(
            await SupplyStepAsync(team.Family, team.PatientId, supply, "complete"),
            HttpStatusCode.Conflict, "item_closed");
    }

    [Fact]
    public async Task Edicao_com_versao_antiga_devolve_o_estado_atual()
    {
        var team = await TeamAsync();
        var supply = await ReadAsync(await PostSupplyAsync(team.Owner, team.PatientId, NewSupply()));
        await ReadAsync(await PostSupplyAsync(team.Owner, team.PatientId, NewSupply("Luvas")));
        await ReadAsync(await SupplyStepAsync(team.Caregiver, team.PatientId, supply, "claim"));

        var stale = await AssertErrorAsync(
            await PutSupplyAsync(team.Owner, team.PatientId, supply, "Fralda M"), HttpStatusCode.Conflict, "conflict");

        var current = stale.GetProperty("current");
        Assert.Equal("claimed", current.GetProperty("status").GetString());
        var fresh = JsonNode.Parse(current.GetRawText())!;
        await AssertErrorAsync(
            await PutSupplyAsync(team.Owner, team.PatientId, fresh, " LUVAS "),
            HttpStatusCode.Conflict, "item_already_listed");
        // Só a escrita muda: o nome normalizado é o mesmo.
        var renamed = await ReadAsync(await PutSupplyAsync(team.Owner, team.PatientId, fresh, "FRALDA G"));
        Assert.Equal(("FRALDA G", "claimed"), (Text(renamed, "title"), Text(renamed, "status")));
    }

    [Fact]
    public async Task So_quem_assumiu_solta()
    {
        var team = await TeamAsync();
        var supply = await ReadAsync(await PostSupplyAsync(team.Owner, team.PatientId, NewSupply()));
        await ReadAsync(await SupplyStepAsync(team.Caregiver, team.PatientId, supply, "claim"));

        await AssertErrorAsync(
            await SupplyStepAsync(team.Owner, team.PatientId, supply, "release"),
            HttpStatusCode.Forbidden, "forbidden");
        var released = await ReadAsync(await SupplyStepAsync(team.Caregiver, team.PatientId, supply, "release"));
        var again = await ReadAsync(await SupplyStepAsync(team.Caregiver, team.PatientId, supply, "release"));

        Assert.Equal(("open", "open"), (Text(released, "status"), Text(again, "status")));
        Assert.Null(released["claimedBy"]);
        Assert.Equal(1, await CountAuditAsync("ShoppingItem", "release"));
    }

    [Fact]
    public async Task C3_8_Desfazer_no_prazo_e_fora_dele()
    {
        var team = await TeamAsync();
        var supply = await ReadAsync(await PostSupplyAsync(team.Owner, team.PatientId, NewSupply()));
        await ReadAsync(await SupplyStepAsync(team.Caregiver, team.PatientId, supply, "claim"));
        await LaterAsync(TimeSpan.FromSeconds(30), team.Caregiver);
        await ReadAsync(await SupplyStepAsync(team.Caregiver, team.PatientId, supply, "complete"));

        // Só quem fez desfaz.
        await AssertErrorAsync(
            await SupplyStepAsync(team.Owner, team.PatientId, supply, "undo"), HttpStatusCode.Conflict, "conflict");
        var reopened = await ReadAsync(await SupplyStepAsync(team.Caregiver, team.PatientId, supply, "undo"));
        Assert.Equal(("claimed", team.CaregiverId), (Text(reopened, "status"), Id(reopened["claimedBy"]!)));
        Assert.Null(reopened["doneBy"]);

        var released = await ReadAsync(await SupplyStepAsync(team.Caregiver, team.PatientId, supply, "undo"));
        Assert.Equal("open", Text(released, "status"));

        await ReadAsync(await SupplyStepAsync(team.Caregiver, team.PatientId, supply, "claim"));
        await LaterAsync(TimeSpan.FromSeconds(61), team.Caregiver);
        await AssertErrorAsync(
            await SupplyStepAsync(team.Caregiver, team.PatientId, supply, "undo"),
            HttpStatusCode.Conflict, "undo_expired");
        await ReadAsync(await SupplyStepAsync(team.Caregiver, team.PatientId, supply, "complete"));
        await LaterAsync(TimeSpan.FromSeconds(61), team.Caregiver);
        await AssertErrorAsync(
            await SupplyStepAsync(team.Caregiver, team.PatientId, supply, "undo"),
            HttpStatusCode.Conflict, "undo_expired");
    }

    [Fact]
    public async Task Desfazer_chegou_recusado_se_o_nome_ja_foi_pedido_de_novo()
    {
        var team = await TeamAsync();
        var supply = await ReadAsync(await PostSupplyAsync(team.Owner, team.PatientId, NewSupply()));
        await ReadAsync(await SupplyStepAsync(team.Caregiver, team.PatientId, supply, "complete"));
        await ReadAsync(await PostSupplyAsync(team.Family, team.PatientId, NewSupply()));

        await AssertErrorAsync(
            await SupplyStepAsync(team.Caregiver, team.PatientId, supply, "undo"), HttpStatusCode.Conflict, "conflict");

        Assert.Equal(
            ["open", "done"], (await SuppliesAsync(team.Owner, team.PatientId)).Select(item => Text(item, "status")));
    }

    [Fact]
    public async Task C1_5_Sem_consentimento_nao_grava_na_reposicao()
    {
        var team = await TeamAsync();
        var supply = await ReadAsync(await PostSupplyAsync(team.Owner, team.PatientId, NewSupply()));
        await team.Owner.PostAsync($"{Route(team.PatientId, "consent")}/revoke", null, Cancellation);

        HttpResponseMessage[] refused =
        [
            await PostSupplyAsync(team.Owner, team.PatientId, NewSupply("Luvas")),
            await PutSupplyAsync(team.Owner, team.PatientId, supply, "Fralda M"),
            await SupplyStepAsync(team.Owner, team.PatientId, supply, "claim"),
            await SupplyStepAsync(team.Owner, team.PatientId, supply, "release"),
            await SupplyStepAsync(team.Owner, team.PatientId, supply, "complete"),
            await SupplyStepAsync(team.Owner, team.PatientId, supply, "undo"),
            await DeleteSupplyAsync(team.Owner, team.PatientId, supply),
        ];

        foreach (var response in refused)
        {
            await AssertErrorAsync(response, HttpStatusCode.Conflict, "consent_required");
        }

        var listed = Assert.Single(await SuppliesAsync(team.Caregiver, team.PatientId));
        Assert.Equal(("Fralda G", "open"), (Text(listed, "title"), Text(listed, "status")));
    }

    [Fact]
    public async Task C1_7_Removido_solta_o_assumido()
    {
        var team = await TeamAsync();
        var claimed = await ReadAsync(await PostSupplyAsync(team.Owner, team.PatientId, NewSupply()));
        var done = await ReadAsync(await PostSupplyAsync(team.Owner, team.PatientId, NewSupply("Luvas")));
        await ReadAsync(await SupplyStepAsync(team.Caregiver, team.PatientId, claimed, "claim"));
        await ReadAsync(await SupplyStepAsync(team.Caregiver, team.PatientId, done, "complete"));

        await ReadAsync(
            await team.Owner.DeleteAsync(Route(team.PatientId, $"members/{team.CaregiverId}"), Cancellation));

        var supplies = await SuppliesAsync(team.Owner, team.PatientId);
        Assert.Equal(["open", "done"], supplies.Select(item => Text(item, "status")));
        Assert.Null(supplies[0]["claimedBy"]);
        Assert.Equal(team.CaregiverId, Id(supplies[1]["doneBy"]!));
        await AssertErrorAsync(
            await SupplyStepAsync(team.Caregiver, team.PatientId, claimed, "claim"),
            HttpStatusCode.NotFound, "not_found");
    }

    private static Task<HttpResponseMessage> PutSupplyAsync(
        HttpClient client, Guid patientId, JsonNode supply, string title) =>
        client.PutAsJsonAsync(
            Route(patientId, $"supplies/{Id(supply)}"),
            new { title, urgent = supply["urgent"]!.GetValue<bool>(), version = supply["version"]!.GetValue<uint>() },
            Cancellation);

    private static Task<HttpResponseMessage> DeleteSupplyAsync(HttpClient client, Guid patientId, JsonNode supply) =>
        client.DeleteAsync(Route(patientId, $"supplies/{Id(supply)}"), Cancellation);
}
