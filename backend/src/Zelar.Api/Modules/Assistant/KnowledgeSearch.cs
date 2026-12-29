using Microsoft.EntityFrameworkCore;
using Pgvector;
using Pgvector.EntityFrameworkCore;
using Zelar.Api.Common;
using Zelar.Api.Data;
using Zelar.Api.Modules.Handoff;

namespace Zelar.Api.Modules.Assistant;

/// <summary>
/// A busca na base de conhecimento de um paciente, pelo sentido e pelas palavras. O sentido acha "passou a noite
/// acordada" em "ela descansou bem?"; as palavras garantem o nome exato, como o de um remédio.
/// </summary>
public class KnowledgeSearch(ZelarDbContext database, IEmbedder embedder, TimeProvider clock)
{
    private const int MaxCandidates = 500;
    private const int MaxNearest = 20;

    // Sempre há um mais próximo, mesmo sem relação: não pode tomar o lugar do que casa e do recente.
    private const int MaxNearestInContext = 6;

    // O usual na junção de listas por posição: dá peso às primeiras sem deixar uma lista mandar sozinha.
    private const int RankOffset = 60;

    private record Found(List<KnowledgeText> Recent, List<(KnowledgeText Text, double Distance)> Near);

    /// <summary>Só o que <paramref name="userId"/> pode ver, do que mais combina para o que menos.</summary>
    public async Task<KnowledgeText[]> FindAsync(
        Guid userId, Guid patientId, string question, int limit, CancellationToken cancellationToken)
    {
        var meaning = await embedder.EmbedQuestionAsync(question, cancellationToken);
        var visible = await HandoffQueries.VisibleAsync(
            database, userId, patientId, clock.GetUtcNow(), cancellationToken);
        Found[] sources =
        [
            await CandidatesAsync(
                KnowledgeSource.Fact, patientId, meaning, KnowledgeText.Of,
                FactRules.Current(database, patientId)
                    .OrderByDescending(fact => fact.CreatedAt),
                cancellationToken),
            await CandidatesAsync(
                KnowledgeSource.Record, patientId, meaning, KnowledgeText.Of,
                KnowledgeTexts.Records(database).Where(record => record.PatientId == patientId)
                    .OrderByDescending(record => record.At),
                cancellationToken),
            await CandidatesAsync(
                KnowledgeSource.Handoff, patientId, meaning, KnowledgeText.Of,
                KnowledgeTexts.Handoffs(database).Where(handoff => visible.Any(seen => seen.Id == handoff.Id))
                    .OrderByDescending(handoff => handoff.SentAt),
                cancellationToken),
            await CandidatesAsync(
                KnowledgeSource.HandoffNote, patientId, meaning, KnowledgeText.Of,
                KnowledgeTexts.Notes(database).Where(note => visible.Any(seen => seen.ShiftId == note.ShiftId))
                    .OrderByDescending(note => note.CreatedAt),
                cancellationToken),
        ];
        var near = sources.SelectMany(source => source.Near).OrderBy(found => found.Distance)
            .Select(found => found.Text);
        var matching = ByWords(question, sources.SelectMany(source => source.Recent));
        // O fato aprendido vale mais que um registro com a mesma palavra: entra nas duas listas de palavras.
        var facts = await FactQueries.MatchingAsync(database, patientId, question, limit, cancellationToken);
        return
        [
            .. Fused(text => (text.Source, text.Id), near, matching, facts.Select(KnowledgeText.Of)).Take(limit),
        ];
    }

    /// <summary>Os fatos para acompanhar uma mensagem: os que combinam e, completando, os mais recentes.</summary>
    /// <param name="meaning">O vetor da mensagem, de <see cref="IEmbedder.EmbedQuestionAsync"/>.</param>
    public async Task<List<PatientFact>> FactsForMessageAsync(
        Guid patientId, string message, Vector? meaning, CancellationToken cancellationToken)
    {
        var current = FactRules.Current(database, patientId).AsNoTracking();
        var nearest = await NearestAsync(KnowledgeSource.Fact, patientId, meaning, current, cancellationToken);
        var near = await current.Where(fact => nearest.Keys.Contains(fact.Id)).ToListAsync(cancellationToken);
        var matching = await FactQueries.MatchingAsync(
            database, patientId, message, FactQueries.InContext, cancellationToken);
        List<PatientFact> facts =
        [
            .. Fused(
                fact => fact.Id, near.OrderBy(fact => nearest[fact.Id]).Take(MaxNearestInContext), matching)
                .Take(FactQueries.InContext),
        ];
        var found = facts.Select(fact => fact.Id).ToList();
        facts.AddRange(await current
            .Where(fact => !found.Contains(fact.Id))
            .OrderByDescending(fact => fact.CreatedAt)
            .Take(FactQueries.InContext - facts.Count)
            .ToListAsync(cancellationToken));
        return facts;
    }

    private async Task<Found> CandidatesAsync<T>(
        KnowledgeSource source, Guid patientId, Vector? meaning, Func<T, KnowledgeText> read, IQueryable<T> texts,
        CancellationToken cancellationToken)
        where T : class
    {
        texts = texts.AsNoTracking();
        var nearest = await NearestAsync(source, patientId, meaning, texts, cancellationToken);
        var recent = await texts.Take(MaxCandidates).ToListAsync(cancellationToken);
        // O vetor alcança também o que ficou para trás dos mais recentes.
        var near = nearest.Count == 0 ? []
            : await texts.Where(text => nearest.Keys.Contains(EF.Property<Guid>(text, "Id")))
                .ToListAsync(cancellationToken);
        return new(
            [.. recent.Select(read)],
            [.. near.Select(read).Select(text => (text, nearest[text.Id]))]);
    }

    /// <returns>A distância de cada texto; nada sem o vetor da pergunta.</returns>
    private async Task<Dictionary<Guid, double>> NearestAsync<T>(
        KnowledgeSource source, Guid patientId, Vector? meaning, IQueryable<T> texts,
        CancellationToken cancellationToken)
        where T : class =>
        meaning is null ? []
            : await database.KnowledgeVectors
                .Where(vector => vector.Source == source && vector.PatientId == patientId
                    && texts.Any(text => EF.Property<Guid>(text, "Id") == vector.SourceId))
                .Select(vector => new { vector.SourceId, Distance = vector.Embedding.CosineDistance(meaning) })
                .OrderBy(vector => vector.Distance)
                .Take(MaxNearest)
                .ToDictionaryAsync(vector => vector.SourceId, vector => vector.Distance, cancellationToken);

    /// <summary>Os que têm alguma palavra da pergunta, mesmo flexionada: compara o começo dela.</summary>
    private static IEnumerable<KnowledgeText> ByWords(string question, IEnumerable<KnowledgeText> texts)
    {
        var stems = FactQueries.Words(TextWords.Of(question))
            .Select(word => $" {word[..Math.Min(word.Length, Math.Max(4, word.Length - 2))]}")
            .Distinct()
            .ToList();
        return texts
            .Select(text => (text, words: $" {TextWords.Of(text.Text)}"))
            .Select(found => (found.text, score: stems.Count(found.words.Contains)))
            .Where(found => found.score > 0)
            .OrderByDescending(found => found.score).ThenByDescending(found => found.text.At)
            .Select(found => found.text);
    }

    /// <summary>Junta as listas pela posição em cada uma: as notas delas não se comparam.</summary>
    private static IEnumerable<T> Fused<T, TKey>(Func<T, TKey> key, params IEnumerable<T>[] lists)
        where TKey : notnull =>
        lists.SelectMany(list => list.Select((item, rank) => (item, rank)))
            .GroupBy(found => key(found.item))
            .OrderByDescending(found => found.Sum(entry => 1.0 / (RankOffset + entry.rank)))
            .Select(found => found.First().item);
}
