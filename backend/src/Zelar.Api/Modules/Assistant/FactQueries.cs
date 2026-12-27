using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Zelar.Api.Common;
using Zelar.Api.Data;

namespace Zelar.Api.Modules.Assistant;

/// <summary>A busca nos fatos: casa qualquer palavra relevante da pergunta.</summary>
public static partial class FactQueries
{
    private const int MaxWords = 60;
    public const int InContext = 12;

    // As que o dicionário do banco não descarta sem o acento, e as que em qualquer pergunta só trazem ruído.
    private static readonly HashSet<string> Ignored =
    [
        "que", "ela", "ele", "dela", "dele", "como", "para", "pra", "com", "uma", "dos", "das", "por", "quando",
        "onde", "quem", "qual", "mais", "muito", "isso", "essa", "esse", "tem", "ter", "foi", "ser", "sobre",
        "nao", "não", "voce", "você", "esta", "está", "estao", "estão", "sao", "são", "tambem", "também", "ate",
        "até", "sera", "será",
    ];

    /// <summary>As palavras da pergunta, com e sem acento.</summary>
    public static string[] Words(string question) =>
    [
        .. Word().Matches(question.ToLowerInvariant()).Select(match => match.Value)
            .Concat(TextWords.Of(question).Split(' '))
            .Where(word => word.Length >= 3 && !Ignored.Contains(word))
            .Distinct()
            .Take(MaxWords),
    ];

    /// <summary>Os vigentes que casam com alguma palavra, do que mais combina para o que menos.</summary>
    public static async Task<List<PatientFact>> MatchingAsync(
        ZelarDbContext database, Guid patientId, string question, int limit, CancellationToken cancellationToken)
    {
        var words = Words(question);
        if (words.Length == 0)
        {
            return [];
        }

        var query = string.Join(" | ", words);
        return await FactRules.Current(database, patientId)
            .AsNoTracking()
            .Where(fact => fact.Search.Matches(EF.Functions.ToTsQuery("portuguese", query)))
            .OrderByDescending(fact => fact.Search.Rank(EF.Functions.ToTsQuery("portuguese", query)))
            .ThenByDescending(fact => fact.CreatedAt)
            .Take(limit)
            .ToListAsync(cancellationToken);
    }

    /// <summary>Os que casam com a mensagem e, completando, os mais recentes.</summary>
    public static async Task<List<PatientFact>> ForMessageAsync(
        ZelarDbContext database, Guid patientId, string message, CancellationToken cancellationToken)
    {
        var facts = await MatchingAsync(database, patientId, message, InContext, cancellationToken);
        var found = facts.Select(fact => fact.Id).ToList();
        facts.AddRange(await FactRules.Current(database, patientId)
            .AsNoTracking()
            .Where(fact => !found.Contains(fact.Id))
            .OrderByDescending(fact => fact.CreatedAt)
            .Take(InContext - facts.Count)
            .ToListAsync(cancellationToken));
        return facts;
    }

    [GeneratedRegex(@"[\p{L}\p{N}]+")]
    private static partial Regex Word();
}
