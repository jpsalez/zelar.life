using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Zelar.Api.Common;
using Zelar.Api.Data;
using Zelar.Api.Modules.Handoff;
using Zelar.Api.Modules.Shifts;

namespace Zelar.Api.Modules.Assistant.Tools;

/// <summary>
/// Procura no que se sabe: fatos, observações e motivos de registros e recados de passagem que quem fala pode ver.
/// Relatos e conversas nunca entram.
/// </summary>
public class SearchKnowledgeTool(ZelarDbContext database, TimeProvider clock) : IAssistantTool
{
    private const int MaxResults = 10;
    private const int MaxCandidates = 500;

    private record Excerpt(string? Id, string Texto, DateTimeOffset Data, string Origem, Guid Author)
    {
        public string Quem { get; init; } = "";
    }

    public string Name => "search_knowledge";

    public string Description =>
        "Procura no que se sabe sobre o paciente: fatos aprendidos, observações e motivos de registros e recados de "
        + "passagem. Não traz relatos nem conversas.";

    public IReadOnlyDictionary<string, JsonElement> Parameters { get; } = new Dictionary<string, JsonElement>
    {
        ["query"] = ToolInput.Described("As palavras do que se procura."),
    };

    public async Task<ToolOutcome> ExecuteAsync(ToolCall call, CancellationToken cancellationToken)
    {
        await PatientAccess.RequireAsync(
            database, call.UserId, call.PatientId, Permission.View, cancellationToken);
        var patient = await database.Patients.AsNoTracking()
            .SingleAsync(entity => entity.Id == call.PatientId, cancellationToken);
        var query = call.Text("query");
        var facts = await FactQueries.MatchingAsync(
            database, patient.Id, query, MaxResults, cancellationToken);
        var records = await RecordsAsync(patient.Id, cancellationToken);
        var handoffs = await HandoffsAsync(call, cancellationToken);
        Excerpt[] found =
        [
            .. facts.Select(fact => new Excerpt(
                fact.Id.ToString(), fact.Text, fact.CreatedAt, "aprendido", fact.AuthorUserId)),
            .. Ranked(query, records.Concat(handoffs)),
        ];
        found = await NamedAsync([.. found.Take(MaxResults)], cancellationToken);
        var result = new
        {
            trechos = found.Select(excerpt => new
            {
                excerpt.Id,
                excerpt.Texto,
                excerpt.Data,
                excerpt.Origem,
                excerpt.Quem,
            }),
        };
        return new(ToolResult.Write(result, patient.TimeZone)) { Source = SourceOf(found.FirstOrDefault()) };
    }

    private static Source SourceOf(Excerpt? first) => first?.Origem switch
    {
        "registro" => new("Tarefas", "/tarefas"),
        "passagem" => new("Passagem", "/passagem-de-turno"),
        _ => new("Ficha", "/ficha"),
    };

    /// <summary>Os que têm alguma palavra da pergunta, mesmo flexionada: compara o começo dela.</summary>
    private static IEnumerable<Excerpt> Ranked(string query, IEnumerable<Excerpt> excerpts)
    {
        var stems = FactQueries.Words(TextWords.Of(query))
            .Select(word => $" {word[..Math.Min(word.Length, Math.Max(4, word.Length - 2))]}")
            .Distinct()
            .ToList();
        return excerpts
            .Select(excerpt => (excerpt, words: $" {TextWords.Of(excerpt.Texto)}"))
            .Select(found => (found.excerpt, score: stems.Count(found.words.Contains)))
            .Where(found => found.score > 0)
            .OrderByDescending(found => found.score).ThenByDescending(found => found.excerpt.Data)
            .Select(found => found.excerpt);
    }

    private async Task<IEnumerable<Excerpt>> RecordsAsync(Guid patientId, CancellationToken cancellationToken)
    {
        var records = await database.CareRecords.AsNoTracking()
            .Where(record => record.PatientId == patientId && record.DeletedAt == null
                && (record.Note != null || record.Reason != null))
            .OrderByDescending(record => record.At)
            .Take(MaxCandidates)
            .ToListAsync(cancellationToken);
        return records.Select(record => new Excerpt(
            null, string.Join(" · ", new[] { record.Title, record.Reason, record.Note }
                .Where(part => !string.IsNullOrEmpty(part))),
            record.At, "registro", record.AuthorUserId));
    }

    private async Task<IEnumerable<Excerpt>> HandoffsAsync(ToolCall call, CancellationToken cancellationToken)
    {
        var visible = await HandoffQueries.VisibleAsync(
            database, call.UserId, call.PatientId, clock.GetUtcNow(), cancellationToken);
        var notes = await visible.Where(handoff => handoff.Note != null)
            .OrderByDescending(handoff => handoff.SentAt)
            .Take(MaxCandidates)
            .Select(handoff => new Excerpt(null, handoff.Note!, handoff.SentAt, "passagem", handoff.FromUserId))
            .ToListAsync(cancellationToken);
        var observations = await (
            from note in database.HandoffNotes
            join handoff in visible on note.ShiftId equals handoff.ShiftId
            where note.DeletedAt == null
            orderby note.CreatedAt descending
            select new Excerpt(null, note.Text, note.CreatedAt, "passagem", note.AuthorUserId))
            .Take(MaxCandidates)
            .ToListAsync(cancellationToken);
        return notes.Concat(observations);
    }

    private async Task<Excerpt[]> NamedAsync(Excerpt[] excerpts, CancellationToken cancellationToken)
    {
        var authors = excerpts.Select(excerpt => excerpt.Author).Distinct().ToList();
        var names = await database.Users.Where(user => authors.Contains(user.Id))
            .ToDictionaryAsync(user => user.Id, user => ShiftCaregiver.FirstName(user.Name), cancellationToken);
        return [.. excerpts.Select(excerpt => excerpt with { Quem = names[excerpt.Author] })];
    }
}
