using System.Globalization;
using Zelar.Api.Common;

namespace Zelar.Api.Modules.Reports;

/// <summary>
/// O que foi conferido, congelado: é o <see cref="Report.Snapshot"/>, de onde saem o PDF e o link. Sem as frases
/// tiradas, sem o texto de antes das edições e sem as fontes, que o PDF não mostra.
/// </summary>
public record ReportDocument(
    ReportType Type, DateOnly From, DateOnly To, string TimeZone, string Nickname, ReportHeader Header,
    ReportBlock[] Blocks, string[] Questions, bool WithoutAi, bool Incomplete, string GeneratedBy,
    DateTimeOffset GeneratedAt, string ReviewedBy, DateTimeOffset ReviewedAt)
{
    public const string Disclaimer =
        "Este relatório não é um laudo e não substitui a avaliação de um profissional de saúde.";

    private static readonly CultureInfo Portuguese = CultureInfo.GetCultureInfo("pt-BR");

    public string Title => Type switch
    {
        ReportType.Doctor => "Relatório para o médico",
        ReportType.Family => "Relatório para a família",
        ReportType.Care => "Relatório do cuidado",
        ReportType.Incidents => "Relatório de ocorrências",
        _ => throw new ArgumentOutOfRangeException(nameof(Type)),
    };

    public string FileName => $"{Title} · {Nickname} · {Short(From)}–{Short(To)}.pdf";

    /// <summary>Só diz que o texto é de IA se sobrou alguma frase dela.</summary>
    public string Conference
    {
        get
        {
            var checkedBy = $"{ReviewedBy} em {Date(PatientTime.ToDate(ReviewedAt, TimeZone))}";
            var opening = !WithoutAi && Blocks.Any(block => block.Sentences.Length > 0)
                ? $"Texto feito por IA e conferido por {checkedBy}."
                : $"Conferido por {checkedBy}.";
            return $"{opening} Fontes: registros do Zelar.";
        }
    }

    public static ReportBlock[] Kept(ReportBlock[] blocks) =>
    [
        .. blocks.Select(block => block with
        {
            Facts = [.. block.Facts.Select(fact => fact with { Sources = [] })],
            Items = [.. block.Items.Select(item => item with { Sources = [] })],
            Charts =
            [
                .. block.Charts.Select(chart => chart with
                {
                    Points = [.. chart.Points.Select(point => point with { Sources = [] })],
                }),
            ],
            Quotes = [.. block.Quotes.Select(quote => quote with { Sources = [] })],
            Sentences =
            [
                .. block.Sentences.Where(sentence => !sentence.Removed)
                    .Select(sentence => new ReportSentence(sentence.Id, sentence.Text, [])),
            ],
        }),
    ];

    public static string Date(DateOnly date) => date.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture);

    private static string Short(DateOnly date) => date.ToString("d MMM", Portuguese).Replace(".", "");
}
