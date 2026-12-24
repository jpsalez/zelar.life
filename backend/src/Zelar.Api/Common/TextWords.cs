using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace Zelar.Api.Common;

public static partial class TextWords
{
    /// <summary>As palavras do texto, em minúsculas, sem acentos nem pontuação. Aceita qualquer entrada.</summary>
    public static string Of(string text)
    {
        var letters = Normalizable(text).Normalize(NormalizationForm.FormD)
            .Where(letter => CharUnicodeInfo.GetUnicodeCategory(letter) != UnicodeCategory.NonSpacingMark);
        return string.Join(' ', Separators().Split(new string([.. letters]).ToLowerInvariant())
            .Where(word => word.Length > 0));
    }

    // Normalize lança com substituto solto, que EnumerateRunes já troca por U+FFFD, e com não caractere.
    private static string Normalizable(string text)
    {
        var valid = new StringBuilder(text.Length);
        foreach (var rune in text.EnumerateRunes())
        {
            var isNoncharacter = (rune.Value & 0xFFFE) == 0xFFFE || rune.Value is >= 0xFDD0 and <= 0xFDEF;
            valid.Append(isNoncharacter ? " " : rune.ToString());
        }

        return valid.ToString();
    }

    [GeneratedRegex(@"[^\p{L}\p{N}]+")]
    private static partial Regex Separators();
}
