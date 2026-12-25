using System.Text.Json.Nodes;
using Zelar.Api.Modules.Team;

namespace Zelar.Tests;

/// <summary>A Reposição pela fila do aparelho, na sincronização e na exportação (contrato 10; 08-reposicao).</summary>
public sealed partial class PatientTests
{
    [Fact]
    public async Task C10_Reposicao_pela_fila_sobe_uma_vez()
    {
        var team = await TeamAsync();
        var draft = NewSupply();
        draft["createdAt"] = _clock.Now.AddHours(-2);
        JsonObject[] items =
        [
            SupplyItem(team.PatientId, draft),
            SupplyItem(team.PatientId, SupplyAction(draft, "claim", _clock.Now.AddHours(-1)), "update"),
            SupplyItem(team.PatientId, SupplyAction(draft, "complete", _clock.Now.AddMinutes(-30)), "update"),
        ];

        var first = await SendAsync(team.Caregiver, items);
        var second = await SendAsync(team.Caregiver, items);

        Assert.Equal(["accepted", "accepted", "accepted"], first.Select(result => Text(result, "outcome")));
        Assert.Equal(["duplicate", "duplicate", "duplicate"], second.Select(result => Text(result, "outcome")));
        var supply = Assert.Single(await SuppliesAsync(team.Owner, team.PatientId));
        Assert.Equal("done", Text(supply, "status"));
        // As horas são as do aparelho.
        Assert.Equal(_clock.Now.AddHours(-2), Instant(supply, "createdAt"));
        Assert.Equal(_clock.Now.AddHours(-1), Instant(supply["claimedBy"]!, "at"));
        Assert.Equal(_clock.Now.AddMinutes(-30), Instant(supply["doneBy"]!, "at"));
        Assert.Equal(1, await CountAuditAsync("ShoppingItem", "create"));
    }

    [Fact]
    public async Task C10_Repetido_offline_cai_no_item_real_e_a_recusa_traz_o_motivo()
    {
        var team = await TeamAsync();
        var real = await ReadAsync(await PostSupplyAsync(team.Owner, team.PatientId, NewSupply()));
        await ReadAsync(await SupplyStepAsync(team.Family, team.PatientId, real, "claim"));
        var repeated = NewSupply("fralda g", urgent: true);
        var late = NewSupply("Luvas");
        late["createdAt"] = _clock.Now.AddHours(1);

        var results = await SendAsync(
            team.Caregiver,
            SupplyItem(team.PatientId, repeated),
            SupplyItem(team.PatientId, SupplyAction(repeated, "claim", _clock.Now), "update"),
            SupplyItem(team.PatientId, SupplyAction(repeated, "complete", _clock.Now), "update"),
            SupplyItem(team.PatientId, SupplyAction(repeated, "claim", _clock.Now), "update"),
            SupplyItem(team.PatientId, late),
            SupplyItem(team.PatientId, new JsonObject { ["id"] = Guid.CreateVersion7() }, "update"),
            SupplyItem(team.PatientId, repeated, "delete"));

        Assert.Equal(
            ["accepted", "rejected", "accepted", "rejected", "accepted", "rejected", "rejected"],
            results.Select(result => Text(result, "outcome")));
        Assert.Equal(
            ["already_claimed", "item_closed", "validation", "validation"],
            results.Select(result => result["code"]?.GetValue<string>()).OfType<string>());
        Assert.EndsWith(" já assumiu.", Text(results[1], "message"));
        var supplies = await SuppliesAsync(team.Owner, team.PatientId);
        var done = supplies.Single(supply => Text(supply, "status") == "done");
        Assert.Equal(
            (Id(real), true, team.CaregiverId),
            (Id(done), done["urgent"]!.GetValue<bool>(), Id(done["doneBy"]!)));
        // A hora adiantada do aparelho não passa da do servidor.
        Assert.Equal(_clock.Now, Instant(supplies.Single(supply => Text(supply, "title") == "Luvas"), "createdAt"));
    }

    [Fact]
    public async Task C10_7_Quem_saiu_ainda_pede_e_marca_chegou_mas_nao_assume()
    {
        var (owner, _) = await SignUpAsync();
        var patientId = await CreatePatientAsync(owner);
        var (caregiver, caregiverId) = await SignUpAsync();
        await AddMemberAsync(caregiverId, patientId, Role.Caregiver, removedAt: _clock.Now.AddHours(-1));
        var before = NewSupply();
        before["createdAt"] = _clock.Now.AddHours(-2);
        var after = NewSupply("Luvas");
        after["createdAt"] = _clock.Now.AddMinutes(-30);

        var results = await SendAsync(
            caregiver,
            SupplyItem(patientId, before),
            SupplyItem(patientId, SupplyAction(before, "claim", _clock.Now.AddHours(-2)), "update"),
            SupplyItem(patientId, after),
            SupplyItem(patientId, SupplyAction(before, "complete", _clock.Now.AddMinutes(-30)), "update"),
            SupplyItem(patientId, NewSupply("Soro")));

        // O item não fica preso com quem não pode mais soltá-lo.
        Assert.Equal(
            ["accepted", "duplicate", "rejected", "rejected", "rejected"],
            results.Select(result => Text(result, "outcome")));
        Assert.All(results.Skip(2), result => Assert.Equal("forbidden", Text(result, "code")));
        var open = Assert.Single(await SuppliesAsync(owner, patientId));
        Assert.Equal(("open", null), (Text(open, "status"), open["claimedBy"]));

        var arrived = await SendAsync(
            caregiver, SupplyItem(patientId, SupplyAction(before, "complete", _clock.Now.AddMinutes(-90)), "update"));

        Assert.Equal("accepted", Text(Assert.Single(arrived), "outcome"));
        Assert.Equal("done", Text(Assert.Single(await SuppliesAsync(owner, patientId)), "status"));
    }

    [Fact]
    public async Task C10_Toque_da_fila_nunca_e_anterior_ao_item()
    {
        var team = await TeamAsync();
        var supply = await ReadAsync(await PostSupplyAsync(team.Owner, team.PatientId, NewSupply()));
        var longAgo = _clock.Now.AddDays(-30);

        var results = await SendAsync(
            team.Caregiver,
            SupplyItem(team.PatientId, SupplyAction(supply, "claim", longAgo), "update"),
            SupplyItem(team.PatientId, SupplyAction(supply, "complete", longAgo), "update"));

        Assert.Equal(["accepted", "accepted"], results.Select(result => Text(result, "outcome")));
        // Com a hora antiga, o item concluído sumiria da lista na hora.
        var done = Assert.Single(await SuppliesAsync(team.Owner, team.PatientId));
        Assert.Equal(
            (Instant(supply, "createdAt"), Instant(supply, "createdAt")),
            (Instant(done["claimedBy"]!, "at"), Instant(done["doneBy"]!, "at")));
    }

    [Fact]
    public async Task Sincronizacao_e_exportacao_trazem_a_reposicao()
    {
        var team = await TeamAsync();
        var open = await ReadAsync(await PostSupplyAsync(team.Caregiver, team.PatientId, NewSupply()));
        await ReadAsync(await PostSupplyAsync(team.Family, team.PatientId, NewSupply("fralda g")));
        var removed = await ReadAsync(await PostSupplyAsync(team.Owner, team.PatientId, NewSupply("Luvas")));
        await DeleteSupplyAsync(team.Owner, team.PatientId, removed);
        var otherPatientId = await CreatePatientAsync(team.Owner);
        await ReadAsync(await PostSupplyAsync(team.Owner, otherPatientId, NewSupply("Soro")));

        var synced = await GetAsync(team.Family, $"/api/v1/sync/changes?patientId={team.PatientId}");
        var export = await GetAsync(team.Owner, Route(team.PatientId, "export"));

        Assert.Equal(Id(open), Id(Assert.Single(synced["supplies"]!.AsArray())!));
        // Na exportação vai também o removido, sem a linha do repetido.
        Assert.Equal(
            ["Fralda G:open", "Luvas:removed"],
            export["supplies"]!.AsArray().Select(supply => $"{Text(supply!, "title")}:{Text(supply!, "status")}"));
        Assert.Contains("\"entityType\":\"ShoppingItem\"", export["audit"]!.ToJsonString());
    }

    private static JsonObject SupplyItem(Guid patientId, JsonObject payload, string operation = "create")
    {
        var item = Item(patientId, payload, operation);
        item["kind"] = "supply";
        return item;
    }

    private static JsonObject SupplyAction(JsonNode supply, string action, DateTimeOffset at) => new()
    {
        ["id"] = supply["id"]!.DeepClone(),
        ["action"] = action,
        ["at"] = at,
    };
}
