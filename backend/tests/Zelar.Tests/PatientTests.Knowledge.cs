using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Zelar.Api.Common;
using Zelar.Api.Data;
using Zelar.Api.Modules.Assistant;

namespace Zelar.Tests;

/// <summary>A busca pelo sentido na base de conhecimento, e o indexador que a mantém em dia.</summary>
public sealed partial class PatientTests
{
    private record KnowledgeQuestion(string Question, int[] Answers);

    private record KnowledgeCases(string[] Texts, KnowledgeQuestion[] Questions);

    [Fact]
    public async Task Busca_acha_pelo_sentido_e_sem_o_servico_segue_pelas_palavras()
    {
        var team = await TeamAsync();
        await ReadAsync(await PostFactAsync(team.Owner, team.PatientId, "Gosta de café sem açúcar"));
        var note = NewRecord();
        note["note"] = "Passou a noite acordada";
        await ReadAsync(await PostRecordAsync(team.Caregiver, team.PatientId, note));
        await IndexAsync();

        Assert.StartsWith("Humor · Passou a noite acordada", (await SearchAsync(team, "ela descansou?"))[0]);
        Assert.Equal("Gosta de café sem açúcar", (await SearchAsync(team, "café"))[0]);

        _embedder.Works = false;
        Assert.Empty(await SearchAsync(team, "ela descansou?"));
        Assert.Equal(["Gosta de café sem açúcar"], await SearchAsync(team, "café"));
    }

    [Fact]
    public async Task Indexador_calcula_so_o_que_mudou_e_tira_o_apagado()
    {
        var team = await TeamAsync();
        var fact = await ReadAsync(await PostFactAsync(team.Owner, team.PatientId, "Gosta de xadrez"));
        await ReadAsync(await PostRecordAsync(team.Owner, team.PatientId, NewRecord("incident")));
        // O humor habitual e o "feito" sem observação não contam nada.
        await ReadAsync(await PostRecordAsync(team.Owner, team.PatientId, NewRecord()));
        await IndexAsync();
        await IndexAsync();
        Assert.Equal(2, _embedder.Embedded.Count);
        Assert.Contains(_embedder.Embedded, text => text.StartsWith("Ocorrência · ") && text.Contains("Queda"));

        var changed = await ReadAsync(await PutFactAsync(team.Owner, team.PatientId, fact, "Gosta de damas"));
        await IndexAsync();
        Assert.Equal("Gosta de damas", _embedder.Embedded[^1]);
        Assert.Equal(3, _embedder.Embedded.Count);

        await team.Owner.DeleteAsync(FactRoute(team.PatientId, changed), Cancellation);
        await IndexAsync();
        await UsingDatabaseAsync(async database => Assert.Equal(
            KnowledgeSource.Record, (await database.KnowledgeVectors.SingleAsync(Cancellation)).Source));
    }

    [Fact]
    public async Task Busca_pelo_sentido_nao_atravessa_paciente_nem_passagem_que_a_pessoa_nao_ve()
    {
        var care = await CareAsync();
        var other = await TeamAsync();
        await ReadAsync(await PostFactAsync(other.Owner, other.PatientId, "Gosta de xadrez"));
        await ReadAsync(await EndAsync(care, NewEnd(note: "Escorregou no box")));
        await IndexAsync();

        Assert.DoesNotContain("Gosta de xadrez", await SearchAsync(care.Owner, care.PatientId, "xadrez"));
        Assert.Contains("Escorregou no box", await SearchAsync(care.Owner, care.PatientId, "ela já caiu?"));
        // Fora do turno, quem não entregou nem leu não vê a passagem.
        Assert.DoesNotContain("Escorregou no box", await SearchAsync(care.Next, care.PatientId, "ela já caiu?"));
    }

    [Fact]
    public async Task Mensagem_leva_o_fato_que_combina_pelo_sentido_mesmo_antigo()
    {
        var team = await TeamAsync();
        await ReadAsync(await PostFactAsync(team.Owner, team.PatientId, "Costuma ficar acordada de madrugada"));
        for (var number = 1; number <= 13; number++)
        {
            _clock.Now = _clock.Now.AddSeconds(1);
            await ReadAsync(await PostFactAsync(team.Owner, team.PatientId, $"Hábito número {number}"));
        }

        await IndexAsync();
        await ReadAsync(await team.Owner.PostAsJsonAsync(
            Messages(team.PatientId), new { id = Guid.CreateVersion7(), text = "Ela descansou?" }, Cancellation));

        Assert.Contains(
            "Costuma ficar acordada", Text(_model.Requests[^1]["messages"]!.AsArray()[^1]!, "content"));
    }

    /// <summary>Com o modelo de verdade, sem custo: ZELAR_EMBEDDINGS_URL=http://127.0.0.1:5091/v1/embeddings.</summary>
    [Fact]
    public async Task Qualidade_da_busca_com_o_modelo_de_vetores()
    {
        var url = Environment.GetEnvironmentVariable("ZELAR_EMBEDDINGS_URL");
        Assert.SkipWhen(url is null, "Defina ZELAR_EMBEDDINGS_URL para medir a busca.");
        var cases = JsonSerializer.Deserialize<KnowledgeCases>(
            await File.ReadAllTextAsync("Assistant/Evals/knowledge.json", Cancellation), JsonSerializerOptions.Web)!;
        var team = await TeamAsync();
        foreach (var text in cases.Texts)
        {
            var record = NewRecord();
            record["note"] = text;
            await ReadAsync(await PostRecordAsync(team.Owner, team.PatientId, record));
        }

        using var http = new HttpClient { BaseAddress = new(url!) };
        var embedder = new GemmaEmbedder(http, NullLogger<GemmaEmbedder>.Instance);
        // O pior caso para a janela do modelo: um token por algarismo ou mais por símbolo.
        await embedder.EmbedTextsAsync(
            [new string('7', 4000), string.Concat(Enumerable.Repeat("🩺", 2000))], Cancellation);
        await IndexAsync(embedder);
        var words = await HitsAsync(new NoEmbedder());
        var meaning = await HitsAsync(embedder);

        TestContext.Current.TestOutputHelper!.WriteLine(
            $"Entre os 10 primeiros, de {cases.Questions.Length}: palavras {words}, com sentido {meaning}");
        Assert.True(meaning >= 0.9 * cases.Questions.Length, $"Só {meaning} de {cases.Questions.Length}.");

        async Task<int> HitsAsync(IEmbedder used)
        {
            await using var scope = _api.Services.CreateAsyncScope();
            var search = new KnowledgeSearch(
                scope.ServiceProvider.GetRequiredService<ZelarDbContext>(), used, _clock);
            var hits = 0;
            foreach (var (question, answers) in cases.Questions)
            {
                var found = await search.FindAsync(team.OwnerId, team.PatientId, question, 10, Cancellation);
                hits += answers.Any(answer => found.Any(text => text.Text.EndsWith(cases.Texts[answer]))) ? 1 : 0;
            }

            return hits;
        }
    }

    private Task IndexAsync(IEmbedder? embedder = null) => new KnowledgeIndexer(
        _api.Services.GetRequiredService<IServiceScopeFactory>(), embedder ?? _embedder,
        _api.Services.GetRequiredService<ChangeFeed>(),
        NullLogger<KnowledgeIndexer>.Instance).RunAsync(null, Cancellation);

    private Task<string[]> SearchAsync(Team team, string query) => SearchAsync(team.Owner, team.PatientId, query);

    private async Task<string[]> SearchAsync(HttpClient client, Guid patientId, string query) =>
        [.. (await RunToolAsync(client, patientId, "search_knowledge", new { query })).Json["trechos"]!.AsArray()
            .Select(excerpt => Text(excerpt!, "texto"))];
}
