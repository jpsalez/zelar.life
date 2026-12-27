using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Zelar.Api.Modules.Assistant;

namespace Zelar.Tests;

/// <summary>Os fatos aprendidos: telas, ferramentas, busca, permissões e a migração do texto antigo.</summary>
public sealed partial class PatientTests
{
    [Fact]
    public async Task Fatos_sao_de_todos_e_so_autor_ou_responsavel_muda_ou_apaga()
    {
        var team = await TeamAsync();
        var mine = await ReadAsync(await PostFactAsync(team.Caregiver, team.PatientId, "Gosta de rádio"));
        var same = await ReadAsync(await PostFactAsync(team.Owner, team.PatientId, "gosta de radio."));

        Assert.Equal(Id(mine), Id(same));
        var seen = Assert.Single(await FactsAsync(team.Family, team.PatientId));
        Assert.Equal(("Carla", "form", false), (Text(seen, "by"), Text(seen, "via"), Flag(seen, "canEdit")));
        Assert.True(Flag(Assert.Single(await FactsAsync(team.Owner, team.PatientId)), "canEdit"));
        await AssertErrorAsync(
            await PutFactAsync(team.Family, team.PatientId, mine, "Gosta de TV"),
            HttpStatusCode.Forbidden, "forbidden");
        await AssertErrorAsync(
            await team.Family.DeleteAsync(FactRoute(team.PatientId, mine), Cancellation),
            HttpStatusCode.Forbidden, "forbidden");

        var changed = await ReadAsync(await PutFactAsync(team.Owner, team.PatientId, mine, "Gosta de TV"));
        await AssertErrorAsync(
            await PutFactAsync(team.Owner, team.PatientId, mine, "Gosta de jornal"),
            HttpStatusCode.Conflict, "conflict");
        foreach (var _ in new[] { 1, 2 })
        {
            var deleted = await team.Caregiver.DeleteAsync(FactRoute(team.PatientId, changed), Cancellation);
            Assert.Equal(HttpStatusCode.NoContent, deleted.StatusCode);
        }

        Assert.Empty(await FactsAsync(team.Owner, team.PatientId));
    }

    [Theory]
    [InlineData("Toma 50 mg depois do almoço")]
    [InlineData("Toma meio comprimido à noite")]
    [InlineData("Pinga 10 gotas antes de dormir")]
    [InlineData("A losartana deixa ela tonta")]
    [InlineData("Passa mal com dipirona")]
    public async Task Dose_remedio_do_plano_e_alergia_nao_viram_fato(string text)
    {
        var team = await TeamAsync();
        await AddItemAsync(team.Owner, team.PatientId, "medications", NewMedication());
        await SetAllergyAsync(team.Owner, team.PatientId, "Dipirona");

        var run = await RunToolAsync(team.Caregiver, team.PatientId, "remember_fact", Fact(text));

        Assert.True(run.IsError, run.Result);
        Assert.Null(run.Reply["saved"]);
        Assert.Empty(await FactsAsync(team.Owner, team.PatientId));
    }

    [Fact]
    public async Task Sem_consentimento_nao_grava_fato_mas_apaga()
    {
        var team = await TeamAsync();
        var fact = await ReadAsync(await PostFactAsync(team.Owner, team.PatientId, "Gosta de rádio"));
        await team.Owner.PostAsync($"{Route(team.PatientId, "consent")}/revoke", null, Cancellation);

        await AssertErrorAsync(
            await PostFactAsync(team.Owner, team.PatientId, "Gosta de TV"),
            HttpStatusCode.Conflict, "consent_required");
        var deleted = await team.Owner.DeleteAsync(FactRoute(team.PatientId, fact), Cancellation);
        Assert.Equal(HttpStatusCode.NoContent, deleted.StatusCode);
    }

    [Fact]
    public async Task Aprender_tem_cartao_nao_repete_e_desfazer_traz_o_antigo_de_volta()
    {
        var team = await TeamAsync();
        var old = await ReadAsync(await PostFactAsync(team.Caregiver, team.PatientId, "Cochila depois do almoço"));

        var run = await RunToolAsync(
            team.Caregiver, team.PatientId, "remember_fact",
            Fact("Cochila antes do almoço", Id(old).ToString()));

        var card = Assert.Single(run.Reply["saved"]!.AsArray())!;
        Assert.Equal(
            ("fact", "Aprendi", "Cochila antes do almoço"),
            (Text(card, "kind"), Text(card, "title"), Text(card, "detail")));
        var current = Assert.Single(await FactsAsync(team.Owner, team.PatientId));
        Assert.Equal("assistant", Text(current, "via"));
        var again = await RunToolAsync(
            team.Caregiver, team.PatientId, "remember_fact", Fact("cochila antes do almoco"));
        Assert.True(again.IsError);
        Assert.Contains(Id(current).ToString(), again.Result);
        Assert.Null(again.Reply["saved"]);

        await ReadAsync(await UndoMessageAsync(team.Caregiver, team.PatientId, Id(run.Reply)));

        Assert.Equal(Id(old), Id(Assert.Single(await FactsAsync(team.Owner, team.PatientId))));
    }

    [Fact]
    public async Task Fato_de_outro_paciente_nao_aparece_no_contexto_na_busca_nem_pelo_id()
    {
        var team = await TeamAsync();
        var other = await TeamAsync();
        var theirs = await ReadAsync(await PostFactAsync(other.Owner, other.PatientId, "Gosta de xadrez"));
        await ReadAsync(await PostFactAsync(team.Owner, team.PatientId, "Gosta de música antiga"));

        var search = await RunToolAsync(
            team.Caregiver, team.PatientId, "search_knowledge", new { query = "gosta de xadrez e musica" });
        var replace = await RunToolAsync(
            team.Caregiver, team.PatientId, "remember_fact", Fact("Gosta de damas", Id(theirs).ToString()));

        var found = Assert.Single(search.Json["trechos"]!.AsArray())!;
        Assert.Equal(("Gosta de música antiga", "aprendido"), (Text(found, "texto"), Text(found, "origem")));
        Assert.Equal("/ficha", Text(search.Reply["action"]!["source"]!, "to"));
        Assert.True(replace.IsError);
        Assert.All(_model.Requests, request => Assert.DoesNotContain("Gosta de xadrez\"", request.ToJsonString()));
        await AssertErrorAsync(
            await PutFactAsync(team.Owner, team.PatientId, theirs, "outro"), HttpStatusCode.NotFound, "not_found");
        await AssertErrorAsync(
            await team.Owner.DeleteAsync(FactRoute(team.PatientId, theirs), Cancellation),
            HttpStatusCode.NotFound, "not_found");
        await AssertErrorAsync(
            await team.Owner.GetAsync(Route(other.PatientId, "facts"), Cancellation),
            HttpStatusCode.NotFound, "not_found");
    }

    [Fact]
    public async Task Contexto_leva_a_tela_e_ate_12_fatos_com_o_que_casa_primeiro()
    {
        var team = await TeamAsync();
        await ReadAsync(await PostFactAsync(team.Owner, team.PatientId, "Fica calma ouvindo música"));
        for (var number = 1; number <= 13; number++)
        {
            _clock.Now = _clock.Now.AddSeconds(1);
            await ReadAsync(await PostFactAsync(team.Owner, team.PatientId, $"Hábito número {number}"));
        }

        await ReadAsync(await team.Caregiver.PostAsJsonAsync(
            Messages(team.PatientId),
            new { id = Guid.CreateVersion7(), text = "Qual música?", screen = "schedule" }, Cancellation));
        var invalid = await team.Caregiver.PostAsJsonAsync(
            Messages(team.PatientId), new { id = Guid.CreateVersion7(), text = "Oi", screen = "outra" },
            Cancellation);

        var context = Text(_model.Requests[^1]["messages"]!.AsArray()[^1]!, "content");
        Assert.Contains("\"tela\":\"schedule\"", context);
        Assert.Contains("Fica calma ouvindo música", context);
        Assert.Equal(12, context.Split("\"texto\":").Length - 1);
        Assert.DoesNotContain("Hábito número 2\"", context);
        await AssertErrorAsync(invalid, HttpStatusCode.BadRequest, "validation");
    }

    [Fact]
    public async Task Migracao_leva_cada_linha_do_texto_antigo_a_um_fato()
    {
        var team = await TeamAsync();
        var userId = team.OwnerId;
        var longLine = $"{string.Join(' ', Enumerable.Repeat("cochila", 60))} {new string('a', 310)}";
        await UsingDatabaseAsync(async database =>
        {
            var migrator = database.GetService<IMigrator>();
            await migrator.MigrateAsync("FamilyCaresToo", Cancellation);
            var text = $"Não gosta de banho frio\r\n\n   \n{longLine}";
            await database.Database.ExecuteSqlAsync(
                $"""
                INSERT INTO "PatientMemories" ("PatientId", "Text", "UpdatedAt", "UpdatedBy")
                VALUES ({team.PatientId}, {text}, {_clock.Now.ToUniversalTime()}, {userId})
                """,
                Cancellation);
            await migrator.MigrateAsync(cancellationToken: Cancellation);
        });

        var facts = await FactsAsync(team.Owner, team.PatientId);

        // Na ordem do texto, sem perder nem partir palavra que caiba num fato.
        Assert.Equal(
            $"Não gosta de banho frio {longLine}".Replace(" ", ""),
            string.Concat(facts.Select(fact => Text(fact, "text"))).Replace(" ", ""));
        Assert.All(facts.Skip(1).SkipLast(2), fact => Assert.EndsWith("cochila", Text(fact, "text")));
        Assert.Equal(HttpStatusCode.OK, (await PostFactAsync(team.Owner, team.PatientId, "Não gosta de banho frio.")).StatusCode);
        Assert.Equal(facts.Length, (await FactsAsync(team.Owner, team.PatientId)).Length);
        await UsingDatabaseAsync(async database => Assert.Single(
            await FactQueries.MatchingAsync(database, team.PatientId, "nao gosta de banho", 5, Cancellation)));
    }

    private static object Fact(string text, string replaces = "") => new { text, replacesFactId = replaces };

    private static bool Flag(JsonNode node, string name) => node[name]!.GetValue<bool>();

    private static Task<HttpResponseMessage> PostFactAsync(HttpClient client, Guid patientId, string text) =>
        client.PostAsJsonAsync(Route(patientId, "facts"), new { id = Guid.CreateVersion7(), text }, Cancellation);

    private static string FactRoute(Guid patientId, JsonNode fact) => Route(patientId, $"facts/{Id(fact)}");

    private static Task<HttpResponseMessage> PutFactAsync(
        HttpClient client, Guid patientId, JsonNode fact, string text) =>
        client.PutAsJsonAsync(
            FactRoute(patientId, fact), new { text, version = fact["version"]!.GetValue<uint>() }, Cancellation);

    private static async Task<JsonNode[]> FactsAsync(HttpClient client, Guid patientId) =>
        [.. (await GetAsync(client, Route(patientId, "facts"))).AsArray().Select(fact => fact!)];
}
