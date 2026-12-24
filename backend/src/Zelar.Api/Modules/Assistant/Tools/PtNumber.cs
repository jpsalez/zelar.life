using System.Globalization;
using System.Text.RegularExpressions;

namespace Zelar.Api.Modules.Assistant.Tools;

/// <summary>
/// Um número como se escreve em pt-BR: o ponto entre grupos de três dígitos é de milhar e a vírgula é decimal.
/// O ponto seguido de outra quantidade de dígitos é decimal.
/// </summary>
public static partial class PtNumber
{
    /// <returns>Nulo se não dá para ter certeza do valor.</returns>
    public static decimal? Parse(string text)
    {
        var digits = Grouped().IsMatch(text) ? text.Replace(".", "") : Plain().IsMatch(text) ? text : null;
        return decimal.TryParse(digits?.Replace(',', '.'), CultureInfo.InvariantCulture, out var number)
            ? number
            : null;
    }

    [GeneratedRegex(@"^[1-9]\d{0,2}(\.\d{3})+(,\d+)?$")]
    private static partial Regex Grouped();

    [GeneratedRegex(@"^\d+([.,]\d+)?$")]
    private static partial Regex Plain();
}
