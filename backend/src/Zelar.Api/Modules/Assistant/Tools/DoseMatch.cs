using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using Zelar.Api.Common;
using Zelar.Api.Modules.Plan;

namespace Zelar.Api.Modules.Assistant.Tools;

/// <summary>
/// Se a dose dita é a do plano (contrato 8, proteção 2). O que não for claramente igual não bate, e o assistente
/// pergunta.
/// </summary>
public static partial class DoseMatch
{
    private static readonly CultureInfo Portuguese = CultureInfo.GetCultureInfo("pt-BR");

    public static bool Matches(string stated, MedicationData plan)
    {
        var said = Normalize(stated);
        return Accepted(plan).Any(dose => Normalize(dose) == said);
    }

    private static IEnumerable<string> Accepted(MedicationData plan)
    {
        var amount = (decimal)plan.Amount;
        var quantity = $"{amount.ToString(Portuguese)} {Unit(plan.Form)}";
        yield return quantity;
        yield return $"{quantity} de {plan.Strength}";

        // Só no que se conta a força vezes a quantidade dá o total; em líquido, a força é uma concentração.
        if (IsCountable(plan.Form) && Weight().Match(Normalize(plan.Strength)) is { Success: true } weight)
        {
            var total = decimal.Parse(weight.Groups[1].Value, CultureInfo.InvariantCulture) * amount;
            yield return $"{total.ToString(Portuguese)} {weight.Groups[2].Value}";
        }
        else if (amount == 1 && IsCountable(plan.Form))
        {
            yield return plan.Strength;
        }
    }

    private static bool IsCountable(MedicationForm form) =>
        form is MedicationForm.Tablet or MedicationForm.Capsule or MedicationForm.Sachet or MedicationForm.Patch;

    private static string Unit(MedicationForm form) => form switch
    {
        MedicationForm.Tablet => "comprimido",
        MedicationForm.Capsule => "capsula",
        MedicationForm.Drops => "gota",
        MedicationForm.Ml => "ml",
        MedicationForm.Sachet => "sache",
        MedicationForm.Patch => "adesivo",
        _ => "aplicacao",
    };

    /// <summary>
    /// Sem acento nem plural, com os números num formato só e colados à unidade. Os demais espaços ficam, para
    /// "1 1/2" não virar outro número.
    /// </summary>
    private static string Normalize(string text)
    {
        var plain = string.Concat(text.ToLowerInvariant().Normalize(NormalizationForm.FormD)
            .Where(letter => CharUnicodeInfo.GetUnicodeCategory(letter) != UnicodeCategory.NonSpacingMark));
        plain = Spaces().Replace(plain, " ").Trim();
        plain = Two().Replace(One().Replace(Half().Replace(plain, "0,5"), "1"), "2");
        plain = Number().Replace(
            plain,
            match => PtNumber.Parse(match.Value)?.ToString("0.############", CultureInfo.InvariantCulture)
                ?? match.Value);
        plain = Plural().Replace(plain, "$1").Replace("aplicacoes", "aplicacao");
        return SpaceBeforeUnit().Replace(plain, "");
    }

    [GeneratedRegex(@"^(\d+(?:\.\d+)?)(mg|mcg|g|ui)$")]
    private static partial Regex Weight();

    [GeneratedRegex(@"\d+(?:[.,]\d+)*")]
    private static partial Regex Number();

    [GeneratedRegex(@"\s+")]
    private static partial Regex Spaces();

    [GeneratedRegex(@"(?<=\d) (?=[a-z%])")]
    private static partial Regex SpaceBeforeUnit();

    [GeneratedRegex(@"\b(um|uma)\b")]
    private static partial Regex One();

    [GeneratedRegex(@"\b(dois|duas)\b")]
    private static partial Regex Two();

    [GeneratedRegex(@"\b(meio|meia)\b|(?<![\d.,])1/2\b")]
    private static partial Regex Half();

    [GeneratedRegex("(comprimido|capsula|gota|sache|adesivo)s")]
    private static partial Regex Plural();
}
