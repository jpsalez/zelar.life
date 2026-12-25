using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;

namespace Zelar.Tests;

/// <summary>A lista de Reposição (contrato 4.1; 08-reposicao).</summary>
public sealed partial class PatientTests
{
    [Fact]
    public async Task C4_1_Repetido_nao_duplica()
    {
        var team = await TeamAsync();
        var first = await ReadAsync(await PostSupplyAsync(team.Caregiver, team.PatientId, NewSupply("Fralda G")));

        foreach (var title in new[] { "fralda g", "  FRALDA   G ", "Frálda G" })
        {
            var draft = NewSupply(title);
            draft["quantity"] = "2 pacotes";
            var response = await PostSupplyAsync(team.Family, team.PatientId, draft);

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            var repeated = await ReadAsync(response);
            Assert.Equal((Id(first), true), (Id(repeated), repeated["alreadyListed"]!.GetValue<bool>()));
        }

        var listed = Assert.Single(await SuppliesAsync(team.Owner, team.PatientId));
        Assert.Equal(("Fralda G", "2 pacotes"), (Text(listed, "title"), Text(listed, "quantity")));
        Assert.Equal("open", Text(listed, "status"));
    }

    [Fact]
    public async Task C4_1_Repetido_urgente_torna_urgente()
    {
        var team = await TeamAsync();
        var draft = NewSupply("Luvas");
        draft["quantity"] = "1 caixa";
        await ReadAsync(await PostSupplyAsync(team.Caregiver, team.PatientId, draft));
        var repeated = NewSupply("luvas", urgent: true);
        (repeated["quantity"], repeated["notes"]) = ("3 caixas", "Tamanho M");

        var merged = await ReadAsync(await PostSupplyAsync(team.Family, team.PatientId, repeated));

        Assert.True(merged["urgent"]!.GetValue<bool>());
        // O que já estava preenchido fica; o vazio recebe o que veio.
        Assert.Equal(("1 caixa", "Tamanho M"), (Text(merged, "quantity"), Text(merged, "notes")));
        Assert.Single(await SuppliesAsync(team.Owner, team.PatientId));
        Assert.Contains("\"urgent\": false", Assert.Single(await AuditBeforeAsync("update")));
    }

    [Fact]
    public async Task C4_1_Cada_papel_adiciona()
    {
        var team = await TeamAsync();
        var (stranger, _) = await SignUpAsync();

        (HttpClient Client, string Title)[] requests =
            [(team.Owner, "Fralda"), (team.Caregiver, "Luvas"), (team.Family, "Pomada")];

        foreach (var (client, title) in requests)
        {
            var response = await PostSupplyAsync(client, team.PatientId, NewSupply(title));

            Assert.Equal(HttpStatusCode.Created, response.StatusCode);
            var supply = await ReadAsync(response);
            Assert.Equal(("form", "open"), (Text(supply["createdBy"]!, "via"), Text(supply, "status")));
        }

        Assert.Equal(3, (await SuppliesAsync(team.Family, team.PatientId)).Length);
        var listed = (await SuppliesAsync(team.Owner, team.PatientId))[0];
        await AssertErrorAsync(
            await PostSupplyAsync(stranger, team.PatientId, NewSupply("Soro")), HttpStatusCode.NotFound, "not_found");
        await AssertErrorAsync(
            await stranger.GetAsync(Route(team.PatientId, "supplies"), Cancellation),
            HttpStatusCode.NotFound, "not_found");
        foreach (var step in new[] { "claim", "complete", "release", "undo" })
        {
            await AssertErrorAsync(
                await SupplyStepAsync(stranger, team.PatientId, listed, step), HttpStatusCode.NotFound, "not_found");
        }
    }

    [Fact]
    public async Task C10_1_Mesmo_id_reenviado_devolve_o_existente()
    {
        var team = await TeamAsync();
        var draft = NewSupply("Fralda G");
        await ReadAsync(await PostSupplyAsync(team.Caregiver, team.PatientId, draft));

        var again = await PostSupplyAsync(team.Caregiver, team.PatientId, draft);

        Assert.Equal(HttpStatusCode.OK, again.StatusCode);
        Assert.Null((await ReadAsync(again))["alreadyListed"]);
        Assert.Single(await SuppliesAsync(team.Owner, team.PatientId));
        await AssertErrorAsync(
            await PostSupplyAsync(team.Family, team.PatientId, draft), HttpStatusCode.Conflict, "id_in_use");
        Assert.Equal(1, await CountAuditAsync("ShoppingItem", "create"));
    }

    [Fact]
    public async Task C10_1_Mesmo_id_com_outro_nome_e_conflito()
    {
        var team = await TeamAsync();
        var draft = NewSupply("Fralda G");
        await ReadAsync(await PostSupplyAsync(team.Caregiver, team.PatientId, draft));
        draft["title"] = "Luvas";

        var problem = await AssertErrorAsync(
            await PostSupplyAsync(team.Caregiver, team.PatientId, draft), HttpStatusCode.Conflict, "conflict");
        var queued = Assert.Single(await SendAsync(team.Caregiver, SupplyItem(team.PatientId, draft)));

        Assert.Equal("Fralda G", problem.GetProperty("current").GetProperty("title").GetString());
        Assert.Equal(("rejected", "conflict"), (Text(queued, "outcome"), Text(queued, "code")));
        Assert.Equal("Fralda G", Text(queued["current"]!, "title"));
        Assert.Equal("Fralda G", Text(Assert.Single(await SuppliesAsync(team.Owner, team.PatientId)), "title"));
    }

    [Fact]
    public async Task Dois_pedidos_simultaneos_com_o_mesmo_nome_viram_um_item()
    {
        var team = await TeamAsync();

        var responses = await Task.WhenAll(
            PostSupplyAsync(team.Caregiver, team.PatientId, NewSupply("Fralda G")),
            PostSupplyAsync(team.Family, team.PatientId, NewSupply("fralda g")));

        Assert.Equal(
            [HttpStatusCode.OK, HttpStatusCode.Created], responses.Select(response => response.StatusCode).Order());
        Assert.Single(await SuppliesAsync(team.Owner, team.PatientId));
    }

    [Theory]
    [InlineData("""{"title": "Fralda"}""")]
    [InlineData("""{"id": "00000000-0000-0000-0000-000000000000", "title": "Fralda"}""")]
    [InlineData("""{"id": "0197f3a0-0000-7000-8000-000000000001", "title": "   "}""")]
    [InlineData("""{"id": "0197f3a0-0000-7000-8000-000000000001"}""")]
    [InlineData("""{"id": "0197f3a0-0000-7000-8000-000000000001", "title": "Fralda", "urgent": "sim"}""")]
    [InlineData(
        """{"id": "0197f3a0-0000-7000-8000-000000000001", "title": "Fralda", "createdAt": "0001-01-01T00:00:00Z"}""")]
    public async Task Item_invalido_da_400(string body)
    {
        var team = await TeamAsync();
        var draft = JsonNode.Parse(body)!.AsObject();

        await AssertErrorAsync(
            await PostSupplyAsync(team.Owner, team.PatientId, draft), HttpStatusCode.BadRequest, "validation");
    }

    [Theory]
    [InlineData("title", 81)]
    [InlineData("quantity", 41)]
    [InlineData("notes", 501)]
    public async Task Texto_longo_demais_da_400(string field, int length)
    {
        var team = await TeamAsync();
        var draft = NewSupply();
        draft[field] = new string('a', length);

        await AssertErrorAsync(
            await PostSupplyAsync(team.Owner, team.PatientId, draft), HttpStatusCode.BadRequest, "validation");
    }

    [Fact]
    public async Task C4_1_Segundo_eu_compro_recusado()
    {
        var team = await TeamAsync();
        var supply = await ReadAsync(await PostSupplyAsync(team.Owner, team.PatientId, NewSupply()));

        var claimed = await ReadAsync(await SupplyStepAsync(team.Caregiver, team.PatientId, supply, "claim"));
        var again = await ReadAsync(await SupplyStepAsync(team.Caregiver, team.PatientId, supply, "claim"));
        var second = await AssertErrorAsync(
            await SupplyStepAsync(team.Family, team.PatientId, supply, "claim"),
            HttpStatusCode.Conflict, "already_claimed");

        Assert.Equal(("claimed", team.CaregiverId), (Text(claimed, "status"), Id(claimed["claimedBy"]!)));
        Assert.Equal(claimed["claimedBy"]!.ToJsonString(), again["claimedBy"]!.ToJsonString());
        Assert.EndsWith(" já assumiu.", second.GetProperty("detail").GetString());
        Assert.Equal(1, await CountAuditAsync("ShoppingItem", "claim"));
    }

    [Fact]
    public async Task Eu_compro_de_novo_em_item_removido_e_recusado()
    {
        var team = await TeamAsync();
        var supply = await ReadAsync(await PostSupplyAsync(team.Owner, team.PatientId, NewSupply()));
        await ReadAsync(await SupplyStepAsync(team.Caregiver, team.PatientId, supply, "claim"));
        await DeleteSupplyAsync(team.Owner, team.PatientId, supply);

        await AssertErrorAsync(
            await SupplyStepAsync(team.Caregiver, team.PatientId, supply, "claim"),
            HttpStatusCode.Conflict, "item_closed");
    }

    [Fact]
    public async Task Dois_eu_compro_simultaneos_vale_o_primeiro()
    {
        var team = await TeamAsync();
        var supply = await ReadAsync(await PostSupplyAsync(team.Owner, team.PatientId, NewSupply()));

        var responses = await Task.WhenAll(
            SupplyStepAsync(team.Caregiver, team.PatientId, supply, "claim"),
            SupplyStepAsync(team.Family, team.PatientId, supply, "claim"));

        Assert.Equal(
            [HttpStatusCode.OK, HttpStatusCode.Conflict], responses.Select(response => response.StatusCode).Order());
    }

    [Fact]
    public async Task C4_1_Chegou_sem_assumir_e_o_segundo_nao_troca_o_autor()
    {
        var team = await TeamAsync();
        var supply = await ReadAsync(await PostSupplyAsync(team.Owner, team.PatientId, NewSupply()));

        var done = await ReadAsync(await SupplyStepAsync(team.Family, team.PatientId, supply, "complete"));
        var second = await ReadAsync(await SupplyStepAsync(team.Caregiver, team.PatientId, supply, "complete"));

        Assert.Equal("done", Text(done, "status"));
        Assert.Null(done["claimedBy"]);
        Assert.Equal(done["doneBy"]!.ToJsonString(), second["doneBy"]!.ToJsonString());
        await AssertErrorAsync(
            await SupplyStepAsync(team.Caregiver, team.PatientId, supply, "claim"),
            HttpStatusCode.Conflict, "item_closed");
        // Depois de "Chegou", o mesmo nome é um item novo (spec 13, regra 5).
        var asked = await PostSupplyAsync(team.Caregiver, team.PatientId, NewSupply());
        Assert.Equal(HttpStatusCode.Created, asked.StatusCode);
        Assert.Equal(
            ["open", "done"], (await SuppliesAsync(team.Owner, team.PatientId)).Select(item => Text(item, "status")));
    }

    [Fact]
    public async Task Concluido_sai_da_lista_depois_de_7_dias()
    {
        var team = await TeamAsync();
        var supply = await ReadAsync(await PostSupplyAsync(team.Owner, team.PatientId, NewSupply()));
        await ReadAsync(await SupplyStepAsync(team.Owner, team.PatientId, supply, "complete"));

        await LaterAsync(TimeSpan.FromDays(7).Add(TimeSpan.FromMinutes(-1)), team.Owner);
        Assert.Single(await SuppliesAsync(team.Owner, team.PatientId));
        await LaterAsync(TimeSpan.FromMinutes(2), team.Owner);

        Assert.Empty(await SuppliesAsync(team.Owner, team.PatientId));
    }

    [Fact]
    public async Task Operacao_sobre_id_juntado_atinge_o_item_real()
    {
        var team = await TeamAsync();
        var real = await ReadAsync(await PostSupplyAsync(team.Owner, team.PatientId, NewSupply("Fralda G")));
        var repeated = NewSupply("fralda g");
        await ReadAsync(await PostSupplyAsync(team.Caregiver, team.PatientId, repeated));

        var claimed = await ReadAsync(await SupplyStepAsync(team.Caregiver, team.PatientId, repeated, "claim"));
        var done = await ReadAsync(await SupplyStepAsync(team.Caregiver, team.PatientId, repeated, "complete"));
        var resent = await ReadAsync(await PostSupplyAsync(team.Caregiver, team.PatientId, repeated));

        Assert.Equal((Id(real), "claimed"), (Id(claimed), Text(claimed, "status")));
        Assert.Equal((Id(real), "done"), (Id(done), Text(done, "status")));
        Assert.Equal(Id(real), Id(resent));
        Assert.Single(await SuppliesAsync(team.Owner, team.PatientId));
    }

    [Fact]
    public async Task C2_10_Esta_acabando_cria_uma_vez()
    {
        var team = await TeamAsync();
        var medication = await AddItemAsync(team.Owner, team.PatientId, "medications", NewMedication());
        var routine = await AddItemAsync(team.Owner, team.PatientId, "routines", NewRoutine("walk"));
        var otherPatientId = await CreatePatientAsync(team.Owner);
        var foreign = await AddItemAsync(team.Owner, otherPatientId, "medications", NewMedication());

        var first = await PostSupplyAsync(team.Caregiver, team.PatientId, RunningOut(medication));
        var second = await PostSupplyAsync(team.Family, team.PatientId, RunningOut(medication));

        Assert.Equal(HttpStatusCode.Created, first.StatusCode);
        Assert.Equal(HttpStatusCode.OK, second.StatusCode);
        Assert.True((await ReadAsync(second))["alreadyListed"]!.GetValue<bool>());
        var listed = Assert.Single(await SuppliesAsync(team.Owner, team.PatientId));
        Assert.Equal(Id(medication), listed["medicationId"]!.GetValue<Guid>());
        foreach (var item in new[] { routine, foreign })
        {
            await AssertErrorAsync(
                await PostSupplyAsync(team.Caregiver, team.PatientId, RunningOut(item)),
                HttpStatusCode.BadRequest, "validation");
        }
    }

    private static JsonObject RunningOut(JsonNode planItem)
    {
        var draft = NewSupply("Losartana 50 mg");
        draft["medicationId"] = planItem["id"]!.DeepClone();
        return draft;
    }

    private static JsonObject NewSupply(string title = "Fralda G", bool urgent = false) => new()
    {
        ["id"] = Guid.CreateVersion7(),
        ["title"] = title,
        ["urgent"] = urgent,
    };

    private static Task<HttpResponseMessage> PostSupplyAsync(HttpClient client, Guid patientId, JsonObject draft) =>
        client.PostAsJsonAsync(Route(patientId, "supplies"), draft, Cancellation);

    /// <param name="step"><c>claim</c>, <c>release</c>, <c>complete</c> ou <c>undo</c>.</param>
    private static Task<HttpResponseMessage> SupplyStepAsync(
        HttpClient client, Guid patientId, JsonNode supply, string step) =>
        client.PostAsync(Route(patientId, $"supplies/{Id(supply)}/{step}"), null, Cancellation);

    private static async Task<JsonNode[]> SuppliesAsync(HttpClient client, Guid patientId) =>
        [.. (await GetAsync(client, Route(patientId, "supplies"))).AsArray().Select(item => item!)];

    /// <summary>O "antes" de cada entrada da auditoria da Reposição com esta ação.</summary>
    private async Task<string?[]> AuditBeforeAsync(string action)
    {
        string?[] before = [];
        await UsingDatabaseAsync(async database => before = await database.AuditEntries
            .Where(entry => entry.EntityType == "ShoppingItem" && entry.Action == action)
            .Select(entry => entry.Before)
            .ToArrayAsync(Cancellation));
        return before;
    }

    private async Task<int> CountAuditAsync(string entityType, string action)
    {
        var count = 0;
        await UsingDatabaseAsync(async database => count = await database.AuditEntries.CountAsync(
            entry => entry.EntityType == entityType && entry.Action == action, Cancellation));
        return count;
    }
}
