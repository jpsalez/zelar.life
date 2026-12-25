using System.Text.RegularExpressions;

namespace Zelar.Api.Modules.Reports;

/// <summary>Uma seção como o modelo a devolveu.</summary>
public record DraftSection(string Key, DraftSentence[] Sentences);

public record DraftSentence(string Text, string[] Sources);

/// <param name="Reason">Por que a frase não entrou no relatório.</param>
public record DiscardedSentence(string Section, string Text, string Reason);

public record FilteredSentences(
    IReadOnlyDictionary<string, ReportSentence[]> Accepted, DiscardedSentence[] Discarded);

/// <summary>O que o servidor aceita do texto do agente (contrato 9.3; spec 07, Fontes e proteções).</summary>
public static partial class SentenceFilter
{
    public const int MaxLength = 500;
    public const int MaxPerSection = 12;
    public const int MaxPerReport = 40;

    public static FilteredSentences Apply(IEnumerable<DraftSection> sections, ReportPrompt prompt)
    {
        var accepted = prompt.Sections.ToDictionary(key => key, _ => new List<ReportSentence>());
        var discarded = new List<DiscardedSentence>();
        foreach (var section in sections)
        {
            var kept = accepted.GetValueOrDefault(section.Key);
            foreach (var sentence in section.Sentences)
            {
                var text = PlainText(sentence.Text);
                var reason = kept is null ? "unknown_section" : Rejection(text, sentence.Sources, prompt.Sent);
                reason ??= kept!.Count >= MaxPerSection || accepted.Values.Sum(list => list.Count) >= MaxPerReport
                    ? "over_limit"
                    : null;
                if (reason is not null)
                {
                    discarded.Add(new(WithoutNull(section.Key), WithoutNull(sentence.Text), reason));
                    continue;
                }

                kept!.Add(new(
                    Guid.CreateVersion7(), text,
                    [.. sentence.Sources.SelectMany(id => prompt.Sent[id].Sources).Distinct()]));
            }
        }

        return new(accepted.ToDictionary(entry => entry.Key, entry => entry.Value.ToArray()), [.. discarded]);
    }

    /// <summary>O banco não guarda o caractere nulo.</summary>
    public static string WithoutNull(string text) => text.Replace("\0", "");

    private static string? Rejection(string text, string[] ids, IReadOnlyDictionary<string, SentItem> sent)
    {
        if (text.Length is 0 or > MaxLength)
        {
            return "length";
        }

        if (ids.Length == 0)
        {
            return "no_source";
        }

        if (!ids.All(sent.ContainsKey))
        {
            return "unknown_source";
        }

        // Um id no texto não diz nada a quem lê, e o número dele passaria por dado.
        if (ShortIdPattern().Matches(text).Any(match => sent.ContainsKey(match.Value)))
        {
            return "id_in_text";
        }

        var numbers = new SentenceNumbers();
        foreach (var id in ids)
        {
            numbers.Add(sent[id]);
        }

        if (!numbers.Covers(text))
        {
            return "number";
        }

        return ForbiddenTerms.Appear(text) ? "term" : null;
    }

    /// <summary>Sem HTML, marcação nem caracteres de controle: a frase é mostrada e impressa como veio.</summary>
    private static string PlainText(string text)
    {
        // Os invisíveis saem sem deixar espaço, ou partiriam uma palavra da lista de termos.
        var plain = InvisiblePattern().Replace(text, "");
        plain = TagPattern().Replace(plain, " ");
        plain = LinkPattern().Replace(plain, "$1");
        plain = MarkPattern().Replace(plain, "");
        return SpacePattern().Replace(plain, " ").Trim();
    }

    [GeneratedRegex(@"</?[a-zA-Z!][^>]*>")]
    private static partial Regex TagPattern();

    [GeneratedRegex(@"\[([^\]]*)\]\([^)]*\)")]
    private static partial Regex LinkPattern();

    [GeneratedRegex(@"\*+|__+|`+|^\s*(?:#+|-|•)\s+")]
    private static partial Regex MarkPattern();

    [GeneratedRegex(@"\p{Cf}+")]
    private static partial Regex InvisiblePattern();

    [GeneratedRegex(@"[\s\p{Cc}]+")]
    private static partial Regex SpacePattern();

    [GeneratedRegex(@"\b[rf]\d+\b")]
    private static partial Regex ShortIdPattern();
}
