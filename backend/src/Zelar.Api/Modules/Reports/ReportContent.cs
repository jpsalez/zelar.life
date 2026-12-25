using System.Globalization;

namespace Zelar.Api.Modules.Reports;

/// <summary>Como o paciente era quando o relatório foi gerado.</summary>
public record ReportHeader(string Name, int Age, string[] Conditions, string[] Allergies);

/// <summary>Todo número, item, ponto e citação leva os ids das fontes.</summary>
public record ReportFact(string Label, string Value, Guid[] Sources);

public record ReportItem(DateTimeOffset At, string Text, string By, Guid[] Sources);

public record ChartPoint(DateTimeOffset At, double Value, bool OutOfRange, Guid[] Sources);

/// <param name="Normal">A faixa normal, mínimo e máximo; o peso não tem.</param>
public record ReportChart(string Measure, string Label, double[]? Normal, ChartPoint[] Points);

/// <summary>Um relato marcado, igual ao original (contrato 9.3a).</summary>
public record ReportQuote(DateTimeOffset At, string Text, string? Involved, string By, Guid[] Sources);

/// <summary>Frase escrita pela IA; editada ou tirada por uma pessoa, diz isso.</summary>
public record ReportSentence(Guid Id, string Text, Guid[] Sources)
{
    /// <summary>O texto do agente, guardado na primeira edição.</summary>
    public string? OriginalText { get; init; }
    public string? EditedBy { get; init; }
    public DateTimeOffset? EditedAt { get; init; }
    public bool Removed { get; init; }
}

public record ReportBlock(string Key, string Title)
{
    public ReportFact[] Facts { get; init; } = [];
    public ReportItem[] Items { get; init; } = [];
    public ReportChart[] Charts { get; init; } = [];
    public ReportQuote[] Quotes { get; init; } = [];
    public ReportSentence[] Sentences { get; init; } = [];
}

public record SourceRecord(Guid Id, DateTimeOffset At, string By, string Description);

public static class ReportFormat
{
    /// <summary>Com até uma casa e vírgula.</summary>
    public static string Number(double value) => Math.Round(value, 1, MidpointRounding.AwayFromZero)
        .ToString("0.#", CultureInfo.InvariantCulture).Replace('.', ',');

    public static string Duration(TimeSpan time) => $"{(int)time.TotalHours} h {time.Minutes:00}";

    public static string Capitalized(string text) => text.Length == 0 ? text : char.ToUpper(text[0]) + text[1..];
}
