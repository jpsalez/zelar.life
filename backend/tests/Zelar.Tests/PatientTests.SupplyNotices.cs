using System.Net;
using System.Text.Json.Nodes;
using Zelar.Api.Modules.Inbox;

namespace Zelar.Tests;

/// <summary>Os avisos da Reposição: urgente na hora, os demais no resumo (contrato 6).</summary>
public sealed partial class PatientTests
{
    [Fact]
    public async Task C6_Urgente_avisa_na_hora()
    {
        var team = await TeamAsync();

        await ReadAsync(await PostSupplyAsync(team.Caregiver, team.PatientId, NewSupply("Luvas")));
        Assert.Empty(await NoticeKindsAsync(team.Owner));
        var draft = NewSupply(urgent: true);
        draft["notes"] = "segredo";
        await ReadAsync(await PostSupplyAsync(team.Caregiver, team.PatientId, draft));
        await ReadAsync(await PostSupplyAsync(team.Caregiver, team.PatientId, draft));

        foreach (var client in new[] { team.Owner, team.Family })
        {
            var item = Assert.Single(await InboxAsync(client));
            Assert.Equal(
                ("supply_item", "Reposição urgente", "Fralda G", "/reposicao"),
                (Text(item, "kind"), Text(item, "title"), Text(item, "detail"), Text(item, "link")));
            Assert.Equal("""["buy","arrived"]""", item["actions"]!.ToJsonString());
            Assert.False(item["pending"]!.GetValue<bool>());
            Assert.DoesNotContain("segredo", item.ToJsonString());
        }

        // Quem pediu não é avisado do próprio pedido.
        Assert.Empty(await NoticeKindsAsync(team.Caregiver));
        Assert.Equal(
            "Item urgente na Reposição: Dona Maria", PushText.Of(InboxKind.SupplyItem, pending: false, "Dona Maria"));
    }

    [Fact]
    public async Task C6_Virar_urgente_avisa_e_deixar_de_ser_tira_o_aviso()
    {
        var team = await TeamAsync();
        var supply = await ReadAsync(await PostSupplyAsync(team.Caregiver, team.PatientId, NewSupply()));

        var urgent = await ReadAsync(await PutUrgentAsync(team.Owner, team.PatientId, supply, urgent: true));
        Assert.Equal(["supply_item"], await NoticeKindsAsync(team.Caregiver));
        Assert.Equal(["supply_item"], await NoticeKindsAsync(team.Family));
        Assert.Empty(await NoticeKindsAsync(team.Owner));

        var calm = await ReadAsync(await PutUrgentAsync(team.Owner, team.PatientId, urgent, urgent: false));
        Assert.Empty(await NoticeKindsAsync(team.Caregiver));

        // O repetido urgente avisa de novo, menos quem o pediu.
        await ReadAsync(await PostSupplyAsync(team.Family, team.PatientId, NewSupply(urgent: true)));
        Assert.Equal(["supply_item"], await NoticeKindsAsync(team.Caregiver));
        Assert.Equal(["supply_item"], await NoticeKindsAsync(team.Owner));
        Assert.Empty(await NoticeKindsAsync(team.Family));
        Assert.False(calm["urgent"]!.GetValue<bool>());
    }

    [Fact]
    public async Task C6_Chegou_e_remocao_resolvem_o_aviso()
    {
        var team = await TeamAsync();
        var arrived = await ReadAsync(await PostSupplyAsync(team.Caregiver, team.PatientId, NewSupply(urgent: true)));
        var removed = await ReadAsync(
            await PostSupplyAsync(team.Caregiver, team.PatientId, NewSupply("Luvas", urgent: true)));
        Assert.Equal(2, (await InboxAsync(team.Family)).Length);

        await ReadAsync(await SupplyStepAsync(team.Owner, team.PatientId, arrived, "complete"));
        Assert.Equal(
            HttpStatusCode.NoContent, (await DeleteSupplyAsync(team.Owner, team.PatientId, removed)).StatusCode);
        Assert.Empty(await InboxAsync(team.Family));
        Assert.Empty(await InboxAsync(team.Owner));

        // "Chegou" desfeito: o item volta a faltar, e o aviso também.
        await ReadAsync(await SupplyStepAsync(team.Owner, team.PatientId, arrived, "undo"));
        Assert.Equal("Fralda G", Text(Assert.Single(await InboxAsync(team.Family)), "detail"));
    }

    [Fact]
    public async Task C6_Eu_compro_e_chegou_pela_caixa()
    {
        var team = await TeamAsync();
        var supply = await ReadAsync(await PostSupplyAsync(team.Caregiver, team.PatientId, NewSupply(urgent: true)));
        var ownerItem = Assert.Single(await InboxAsync(team.Owner));
        var familyItem = Assert.Single(await InboxAsync(team.Family));

        var bought = await ReadAsync(await PostActionAsync(team.Owner, ownerItem, "buy"));
        await ReadAsync(await PostActionAsync(team.Owner, ownerItem, "buy"));
        await AssertErrorAsync(
            await PostActionAsync(team.Family, familyItem, "buy"), HttpStatusCode.Conflict, "already_claimed");

        Assert.StartsWith("Você assumiu às ", Text(bought, "outcome"));
        var claimed = Assert.Single(await SuppliesAsync(team.Caregiver, team.PatientId));
        Assert.Equal(
            (Id(supply), "claimed", team.OwnerId),
            (Id(claimed), Text(claimed, "status"), Id(claimed["claimedBy"]!)));

        var arrived = await ReadAsync(await PostActionAsync(team.Family, familyItem, "arrived"));

        Assert.StartsWith("Você marcou que chegou às ", Text(arrived, "outcome"));
        Assert.Equal("done", Text(Assert.Single(await SuppliesAsync(team.Caregiver, team.PatientId)), "status"));
        Assert.Equal(1, await CountAuditAsync("ShoppingItem", "claim"));
        Assert.Equal(1, await CountAuditAsync("ShoppingItem", "complete"));
    }

    [Fact]
    public async Task C6_Nao_urgente_vai_no_resumo()
    {
        var team = await TeamAsync();
        await ReadAsync(await PostSupplyAsync(team.Caregiver, team.PatientId, NewSupply()));
        await ReadAsync(await PostSupplyAsync(team.Family, team.PatientId, NewSupply("Luvas")));
        // Fora da conta: o urgente já foi avisado, o repetido é o mesmo item, e o removido não falta mais.
        await ReadAsync(await PostSupplyAsync(team.Family, team.PatientId, NewSupply("Soro", urgent: true)));
        await ReadAsync(await PostSupplyAsync(team.Owner, team.PatientId, NewSupply("luvas")));
        var removed = await ReadAsync(await PostSupplyAsync(team.Owner, team.PatientId, NewSupply("Pomada")));
        await DeleteSupplyAsync(team.Owner, team.PatientId, removed);

        await RunJobsAtAsync(Local(2, 20));

        foreach (var client in new[] { team.Owner, team.Caregiver, team.Family })
        {
            var summary = Assert.Single(await KindsOfAsync(client, "daily_summary"));
            Assert.EndsWith("\nItens novos na Reposição: 2.", Text(summary, "detail"));
        }

        // O do dia seguinte não repete os de ontem.
        await RunJobsAtAsync(Local(3, 20));
        var summaries = await KindsOfAsync(team.Owner, "daily_summary");
        Assert.Equal(2, summaries.Length);
        Assert.Single(summaries, summary => Text(summary, "detail").Contains("Reposição"));
    }

    private static Task<HttpResponseMessage> PutUrgentAsync(
        HttpClient client, Guid patientId, JsonNode supply, bool urgent)
    {
        var changed = supply.DeepClone();
        changed["urgent"] = urgent;
        return PutSupplyAsync(client, patientId, changed, Text(supply, "title"));
    }
}
