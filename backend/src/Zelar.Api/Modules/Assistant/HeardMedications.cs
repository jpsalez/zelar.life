using System.Globalization;
using System.Text;
using Zelar.Api.Common;

namespace Zelar.Api.Modules.Assistant;

/// <summary>
/// Conserta no texto ditado os remédios do plano que o transcritor partiu ("Deilôs Artana") ou errou por um som
/// parecido ("depirona"). O que for mais diferente fica como está, e o assistente corrige pelo som ou pergunta.
/// </summary>
public static class HeardMedications
{
    // Palavra curta aparece por acaso dentro das outras.
    private const int MinLetters = 7;

    // As letras do texto seguidas, sem acento, cada uma com a sua posição nele.
    private record Letters(string Text, List<int> Positions, HashSet<int> Starts);

    public static string Fix(string heard, IEnumerable<string> names)
    {
        // Palavra por palavra: "vitamina B" e "vitamina D" só diferem numa letra.
        var words = names.SelectMany(name => name.Split(' '))
            .Where(word => word.Length >= MinLetters && word.All(char.IsLetter))
            .DistinctBy(TextWords.Of)
            .ToList();
        string[] known = [.. words.Select(TextWords.Of)];
        return words.Aggregate(heard, (text, word) => Fix(text, word, known));
    }

    private static string Fix(string text, string word, string[] known)
    {
        var target = TextWords.Of(word);
        var from = 0;
        while (true)
        {
            var letters = Read(text);
            if (Find(letters, target, known, from) is not { } start)
            {
                return text;
            }

            var first = letters.Positions[start];
            var before = text[..first].TrimEnd('-');
            var after = text[(letters.Positions[start + target.Length - 1] + 1)..];
            var left = before.Length > 0 && char.IsLetter(before[^1]) ? " " : "";
            var right = after.Length > 0 && char.IsLetter(after[0]) ? " " : "";
            text = $"{before}{left}{word}{right}{after}";
            from = start + target.Length;
        }
    }

    private static int? Find(Letters letters, string target, string[] known, int from)
    {
        for (var start = from; start <= letters.Text.Length - target.Length; start++)
        {
            // Partido por um espaço. Dentro de uma palavra só, é outro remédio: "metilprednisolona".
            var end = start + target.Length;
            var piece = letters.Text[start..end];
            var isSplit = piece == target
                && Enumerable.Range(start + 1, target.Length - 1).Any(letters.Starts.Contains)
                && !LeavesOneLetter(letters, start, start - 1) && !LeavesOneLetter(letters, end, end + 1);
            var isMisheard = letters.Starts.Contains(start) && letters.Starts.Contains(end)
                && SoundsLike(piece, target) && !known.Contains(piece);
            if (isSplit || isMisheard)
            {
                return start;
            }
        }

        return null;
    }

    // Colado na palavra vizinha: "Dei|losartana" sim, "p|ara dois" (Aradois) não.
    private static bool LeavesOneLetter(Letters letters, int cut, int edge) =>
        !letters.Starts.Contains(cut) && letters.Starts.Contains(edge);

    private static Letters Read(string text)
    {
        var letters = new Letters("", [], []);
        var folded = new StringBuilder();
        var inWord = false;
        for (var position = 0; position < text.Length; position++)
        {
            var isLetter = char.IsLetter(text[position]);
            if (isLetter && !inWord)
            {
                letters.Starts.Add(folded.Length);
            }

            inWord = isLetter;
            // Pontuação e número separam: o nome não atravessa uma vírgula.
            if (isLetter || !(char.IsWhiteSpace(text[position]) || text[position] == '-'))
            {
                if (!isLetter)
                {
                    letters.Starts.Add(folded.Length);
                }

                folded.Append(isLetter ? Fold(text[position]) : '.');
                letters.Positions.Add(position);
            }
        }

        letters.Starts.Add(folded.Length);
        return letters with { Text = folded.ToString() };
    }

    private static char Fold(char letter) =>
        char.ToLower(letter.ToString().Normalize(NormalizationForm.FormD)[0], CultureInfo.InvariantCulture);

    /// <summary>
    /// Só uma vogal por outra, ou M por N. Outra consoante pode ser outro remédio: clonixina e clonidina.
    /// </summary>
    private static bool SoundsLike(string heard, string target) =>
        heard.Zip(target).Where(pair => pair.First != pair.Second).ToList() is [var (first, second)]
        && new[] { "aeiou", "mn" }.Any(sounds => sounds.Contains(first) && sounds.Contains(second));
}
