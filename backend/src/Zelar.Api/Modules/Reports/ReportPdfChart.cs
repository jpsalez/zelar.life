using System.Globalization;
using System.Text;
using Zelar.Api.Common;

namespace Zelar.Api.Modules.Reports;

/// <summary>
/// O gráfico de um sinal: faixa normal ao fundo, círculo dentro dela e losango com o valor fora (contrato 9.3).
/// </summary>
public static class ReportPdfChart
{
    private const int Width = 515;
    private const int Height = 130;
    private const int Left = 34;
    private const int Right = 14;
    private const int Top = 14;
    private const int Bottom = 16;

    public static string Caption(ReportChart chart) => chart.Normal is [var low, var high]
        ? $"{chart.Label} (faixa normal: {ReportFormat.Number(low)} a {ReportFormat.Number(high)})"
        : chart.Label;

    public static string Svg(ReportChart chart, string timeZone)
    {
        double[] values = [.. chart.Points.Select(point => point.Value), .. chart.Normal ?? []];
        var (min, max) = (values.Min(), values.Max());
        var (first, last) = (chart.Points.Min(point => point.At), chart.Points.Max(point => point.At));

        double X(DateTimeOffset at) => first == last
            ? (Left + Width - Right) / 2.0
            : Left + (at - first) / (last - first) * (Width - Left - Right);
        double Y(double value) => min == max
            ? (Top + Height - Bottom) / 2.0
            : Height - Bottom - (value - min) / (max - min) * (Height - Top - Bottom);

        var svg = new StringBuilder(string.Create(
            CultureInfo.InvariantCulture,
            $"""<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 {Width} {Height}" font-family="Lato" font-size="8">"""));
        if (chart.Normal is [var low, var high])
        {
            svg.Append(CultureInfo.InvariantCulture,
                $"""<rect x="{Left}" y="{Y(high):0.#}" width="{Width - Left - Right}" height="{Y(low) - Y(high):0.#}" fill="#e6e0d8"/>""");
        }

        var line = string.Join(' ', chart.Points.Select(point => string.Create(
            CultureInfo.InvariantCulture, $"{X(point.At):0.#},{Y(point.Value):0.#}")));
        svg.Append($"""<polyline points="{line}" fill="none" stroke="#44506f" stroke-width="0.8"/>""");
        foreach (var point in chart.Points)
        {
            var (x, y) = (X(point.At), Y(point.Value));
            svg.Append(FormattableString.Invariant(point.OutOfRange
                ? (FormattableString)$"""<path d="M{x:0.#} {y - 4:0.#}l4 4l-4 4l-4 -4z" fill="#2f3a55"/><text x="{x:0.#}" y="{y - 6:0.#}" text-anchor="middle">{ReportFormat.Number(point.Value)}</text>"""
                : $"""<circle cx="{x:0.#}" cy="{y:0.#}" r="2" fill="#44506f"/>"""));
        }

        svg.Append(CultureInfo.InvariantCulture, $"""<text x="0" y="{Y(max) + 3:0.#}">{ReportFormat.Number(max)}</text>""");
        svg.Append(CultureInfo.InvariantCulture, $"""<text x="0" y="{Y(min) + 3:0.#}">{ReportFormat.Number(min)}</text>""");
        svg.Append($"""<text x="{Left}" y="{Height - 3}">{PatientTime.DayAndTime(first, timeZone)}</text>""");
        svg.Append($"""<text x="{Width - Right}" y="{Height - 3}" text-anchor="end">{PatientTime.DayAndTime(last, timeZone)}</text>""");
        return svg.Append("</svg>").ToString();
    }
}
