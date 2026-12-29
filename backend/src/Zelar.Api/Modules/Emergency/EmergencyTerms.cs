using System.Text.RegularExpressions;
using Zelar.Api.Common;

namespace Zelar.Api.Modules.Emergency;

/// <summary>
/// As frases que abrem a emergência quando escritas ao assistente (contrato 7.1). Regra fixa, sem IA: vale a palavra
/// inteira, sem caixa, acento nem pontuação. Negação, passado e pergunta também casam: o alarme falso se encerra com
/// "Foi engano", e o que se perde sem o alarme não volta.
/// </summary>
public static partial class EmergencyTerms
{
    private static readonly string[] Terms =
    [
        "queda", "quedas", "caí", "caiu", "caíram", "caímos",
        "falta de ar", "falta do ar", "falta ar", "faltando ar", "sem ar",
        "não respira", "não respirava", "não está respirando", "não tá respirando", "não consegue respirar",
        "não está conseguindo respirar", "não tá conseguindo respirar", "sem respirar", "parou de respirar",
        "desmaio", "desmaia", "desmaiei", "desmaiou", "desmaiamos", "desmaiaram", "desmaiando", "desmaiada",
        "desmaiado",
        "engasgo", "engasgou", "engasgada", "engasgado", "engasgando", "sufocada", "sufocado", "sufocando",
        "convulsionou", "convulsionando",
        "sangramento", "sangrando", "hemorragia",
        "inconsciente", "desacordada", "desacordado", "não reage", "não acorda", "não está acordando",
        // "Acorda" sozinho é o que sobra de "acordá-la" sem o hífen.
        "não tá acordando", "não consigo acordar", "não consigo acorda", "não estou conseguindo acordar",
        "não estou conseguindo acorda", "não está reagindo", "não tá reagindo",
        "boca torta", "rosto torto", "fala enrolada", "falando enrolado", "fala embolada", "falando embolado",
        "tendo um avc", "tendo avc", "tendo um derrame", "tendo um infarto", "tendo infarto", "infartando",
    ];

    private static readonly string[] Phrases = [.. Terms.Select(term => $" {TextWords.Of(term)} ")];

    public static bool Matches(string text)
    {
        // "ñ" perde o til na comparação: ele e "n" são o "não" de quem escreve com pressa.
        var words = $" {TextWords.Of(text)} ".Replace(" n ", " nao ");
        return Phrases.Any(words.Contains) || ChestPain().IsMatch(words) || Seizure().IsMatch(words);
    }

    /// <summary>
    /// "Dor no peito", com até duas palavras entre "dor" e "peito", ou até quatro antes de "no peito", "do peito".
    /// </summary>
    [GeneratedRegex(@"\bdor(es)?(( \w+){0,2}|( \w+){0,4} (no|do|de)( seu| meu)?) peitos?\b")]
    private static partial Regex ChestPain();

    /// <summary>
    /// "Convulsão" só acontecendo ("teve uma convulsão") ou como a mensagem inteira: em quem tem epilepsia, a palavra
    /// aparece todo dia ("remédio para convulsão").
    /// </summary>
    [GeneratedRegex(@"^ convuls(ao|oes) $|\b(teve|tendo|deu|dando|sofreu|sofrendo|em|com)( \w+)? convuls(ao|oes)\b")]
    private static partial Regex Seizure();
}
