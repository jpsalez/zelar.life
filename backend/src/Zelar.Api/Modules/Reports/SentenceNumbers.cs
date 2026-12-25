using System.Globalization;
using System.Text.RegularExpressions;
using Zelar.Api.Common;

namespace Zelar.Api.Modules.Reports;

/// <summary>
/// Os números, datas e horas das fontes citadas, para conferir os de uma frase (contrato 9.3). Vale o número inteiro,
/// nunca um pedaço dele, e na dúvida não vale. Número por extenso conta como algarismo; "um" e "uma" são artigos e
/// ficam de fora.
/// </summary>
public partial class SentenceNumbers
{
    private static readonly string[] Months =
        ["jan", "fev", "mar", "abr", "mai", "jun", "jul", "ago", "set", "out", "nov", "dez"];

    private static readonly Dictionary<string, int> Words = new(StringComparer.OrdinalIgnoreCase)
    {
        ["zero"] = 0,
        ["dois"] = 2,
        ["duas"] = 2,
        ["três"] = 3,
        ["quatro"] = 4,
        ["cinco"] = 5,
        ["seis"] = 6,
        ["sete"] = 7,
        ["oito"] = 8,
        ["nove"] = 9,
        ["dez"] = 10,
        ["onze"] = 11,
        ["doze"] = 12,
        ["treze"] = 13,
        ["quatorze"] = 14,
        ["catorze"] = 14,
        ["quinze"] = 15,
        ["dezesseis"] = 16,
        ["dezessete"] = 17,
        ["dezoito"] = 18,
        ["dezenove"] = 19,
        ["vinte"] = 20,
        ["trinta"] = 30,
        ["quarenta"] = 40,
        ["cinquenta"] = 50,
        ["sessenta"] = 60,
        ["setenta"] = 70,
        ["oitenta"] = 80,
        ["noventa"] = 90,
        ["cem"] = 100,
        ["cento"] = 100,
        ["duzentos"] = 200,
        ["trezentos"] = 300,
        ["quatrocentos"] = 400,
        ["quinhentos"] = 500,
        ["seiscentos"] = 600,
        ["setecentos"] = 700,
        ["oitocentos"] = 800,
        ["novecentos"] = 900,
        ["mil"] = 1000,
    };

    /// <param name="Value">Nulo se não dá para ter certeza dele.</param>
    private record Quantity(decimal? Value, bool IsPercent);

    /// <param name="Month">0 em "dia 3", sem mês.</param>
    /// <param name="Otherwise">Os números que o texto também pode querer dizer.</param>
    private record Day(int Number, int Month, int? Year, decimal[] Otherwise)
    {
        public bool Matches((int Day, int Month, int? Year) date) => date.Day == Number
            && (Month == 0 || date.Month == Month) && (Year is null || date.Year is null || date.Year == Year);
    }

    /// <param name="Minute">Nulo em "às 9" e "9h".</param>
    private record Clock(int Hour, int? Minute)
    {
        public bool Matches((int Hour, int Minute) time) =>
            time.Hour == Hour && (Minute is null || time.Minute == Minute);
    }

    private readonly HashSet<decimal> _numbers = [];
    private readonly HashSet<decimal> _percents = [];
    private readonly HashSet<(int Day, int Month, int? Year)> _dates = [];
    private readonly HashSet<(int Hour, int Minute)> _times = [];

    public void Add(SentItem item)
    {
        if (item.Date is { } date)
        {
            _dates.Add((date.Day, date.Month, date.Year));
        }

        if (item.Time is { } time)
        {
            _times.Add((time.Hour, time.Minute));
        }

        foreach (var token in Read(item.Text))
        {
            switch (token)
            {
                case Quantity { Value: { } value } quantity:
                    (quantity.IsPercent ? _percents : _numbers).Add(value);
                    break;
                case Day day:
                    _dates.Add((day.Number, day.Month, day.Year));
                    _numbers.UnionWith(day.Otherwise);
                    break;
                case Clock clock:
                    _times.Add((clock.Hour, clock.Minute ?? 0));
                    break;
            }
        }
    }

    /// <summary>Se tudo o que a frase diz em números está nas fontes somadas.</summary>
    public bool Covers(string sentence) => Read(sentence).All(token => token switch
    {
        Quantity { Value: { } value } quantity => (quantity.IsPercent ? _percents : _numbers).Contains(value),
        Day day => _dates.Any(day.Matches) || AreNumbers(day.Otherwise),
        Clock clock => _times.Any(clock.Matches),
        _ => false,
    });

    private bool AreNumbers(decimal[] values) => values.Length > 0 && values.All(_numbers.Contains);

    private static List<object> Read(string text)
    {
        var tokens = new List<object>();
        Take(ClockPattern(), match => tokens.Add(new Clock(Int(match, 1), Int(match, 2))));
        Take(HourPattern(), match => tokens.Add(new Clock(
            int.Parse(match.Groups["hour"].Value, CultureInfo.InvariantCulture), null)));
        Take(MonthDatePattern(), match =>
        {
            var month = Array.IndexOf(Months, match.Groups[2].Value[..3].ToLowerInvariant()) + 1;
            int? year = match.Groups[3].Success ? Int(match, 3) : null;
            tokens.AddRange(Days(match.Groups[1].Value).Select(day => new Day(day, month, year, [])));
        });
        Take(DayPattern(), match => tokens.AddRange(Days(match.Value).Select(day => new Day(day, 0, null, []))));
        // "12/8" é data ou pressão.
        Take(SlashPattern(), match =>
            tokens.Add(new Day(Int(match, 1), Int(match, 2), null, [Int(match, 1), Int(match, 2)])));
        Take(PercentPattern(), match => tokens.Add(new Quantity(PtNumber.Parse(match.Groups[1].Value), true)));
        Take(NumberPattern, match => tokens.Add(new Quantity(
            Words.TryGetValue(match.Value, out var word) ? word : PtNumber.Parse(match.Value), false)));
        return tokens;

        // O que um formato leu sai do texto, para não ser lido de novo como número solto.
        void Take(Regex pattern, Action<Match> read) => text = pattern.Replace(text, match =>
        {
            read(match);
            return " ";
        });
    }

    private static int Int(Match match, int group) =>
        int.Parse(match.Groups[group].Value, CultureInfo.InvariantCulture);

    private static IEnumerable<int> Days(string list) =>
        DigitsPattern().Matches(list).Select(match => int.Parse(match.Value, CultureInfo.InvariantCulture));

    /// <summary>O número inteiro: com o ponto de milhar ou a parte decimal.</summary>
    private const string Numeral = @"\d{1,3}(?:\.\d{3})+(?:,\d+)?(?!\d)|\d+(?:[.,]\d+)?";

    private static readonly Regex NumberPattern = new(
        $@"{Numeral}|(?<!\p{{L}})(?:{string.Join('|', Words.Keys)})(?!\p{{L}})",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    // Nestes, só 0 a 9: o que casa vira inteiro, e "\d" também aceitaria algarismos de outras escritas.
    private const string DayNumber = "[0-9]{1,2}º?";

    // "3 e 4", "8 a 10" ou "3, 5 e 7"; a vírgula sozinha não faz lista ("dia 3, 5 doses").
    private const string DayList =
        @"(?:(?:" + DayNumber + @"\s*,\s*)*" + DayNumber + @"\s*(?:e|a|-|–)\s*)?" + DayNumber;

    [GeneratedRegex(@"(?<![0-9:.,])([0-9]{1,2})[:h]([0-5][0-9])(?![0-9:])", RegexOptions.IgnoreCase)]
    private static partial Regex ClockPattern();

    // "às 9" ou "9h"; "9 h" e "9 horas", sem "às", são duração.
    [GeneratedRegex(
        @"(?<!\p{L})às\s+(?<hour>[0-9]{1,2})(?![0-9:]|[.,][0-9])(?:\s?h(?:oras?)?(?!\p{L}))?"
        + @"|(?<![0-9:.,])(?<hour>[0-9]{1,2})h(?:s|oras?)?(?![\p{L}0-9])",
        RegexOptions.IgnoreCase)]
    private static partial Regex HourPattern();

    [GeneratedRegex(
        @"(?<![0-9.,])(" + DayList + @")\s+(?:de\s+)?(janeiro|fevereiro|março|abril|maio|junho|julho|agosto|setembro|"
        + @"outubro|novembro|dezembro|jan|fev|mar|abr|mai|jun|jul|ago|set|out|nov|dez)(?!\p{L})"
        + @"(?:\s+de\s+([0-9]{4}))?",
        RegexOptions.IgnoreCase)]
    private static partial Regex MonthDatePattern();

    [GeneratedRegex(
        @"(?<!\p{L})(?:dias\s+" + DayList + @"|dia\s+" + DayNumber + @")(?![0-9º%/]|[.,][0-9])",
        RegexOptions.IgnoreCase)]
    private static partial Regex DayPattern();

    [GeneratedRegex(@"(?<![0-9/.,])([0-9]{1,2})º?/([0-9]{1,2})(?:/[0-9]{2,4})?(?![0-9/]|[.,][0-9])")]
    private static partial Regex SlashPattern();

    [GeneratedRegex("(" + Numeral + @")\s*(?:%|por cento)")]
    private static partial Regex PercentPattern();

    [GeneratedRegex("[0-9]+")]
    private static partial Regex DigitsPattern();
}
