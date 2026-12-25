using System.Text.RegularExpressions;
using Zelar.Api.Common;

namespace Zelar.Api.Modules.Reports;

/// <summary>Diagnóstico, causa e juízo, da lista em Knowledge/forbidden-terms.txt.</summary>
public static class ForbiddenTerms
{
    private static readonly Regex Pattern = new(
        $@"(?<=^| )(?:{string.Join('|', ReportKnowledge.Read("forbidden-terms.txt")
            .Split('\n', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)
            .Where(line => !line.StartsWith('#'))
            .Select(TermPattern))})(?= |$)",
        RegexOptions.Compiled);

    // "Após a refeição" é texto do plano, não coincidência; "logo depois do almoço" continua sendo.
    private static readonly Regex MealTime = new(
        @"(?<=^| )(?<!logo )(?:apos|depois d[aoe]s?)(?: [oa]s?)? "
        + @"(?:refeicao|refeicoes|almoco|jantar|cafe|lanche|ceia)s?(?= |$)",
        RegexOptions.Compiled);

    public static bool Appear(string text) => Pattern.IsMatch(MealTime.Replace(TextWords.Of(text), ""));

    private static string TermPattern(string term) => string.Join(' ', term.Split(' ').Select(
        word => word.EndsWith('*') ? $"{TextWords.Of(word)}[^ ]*" : $"{TextWords.Of(word)}(?:s|es)?"));
}
