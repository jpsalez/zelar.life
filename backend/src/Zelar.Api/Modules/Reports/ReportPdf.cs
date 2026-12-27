using QuestPDF;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;
using Zelar.Api.Common;

namespace Zelar.Api.Modules.Reports;

/// <summary>O PDF do que foi conferido, em A4. Todo texto de pessoa entra como texto, sem marcação.</summary>
public static class ReportPdf
{
    // Teto do tamanho e do tempo: um período de 90 dias cheio de exceções lista milhares de linhas.
    private const int MaxItemsPerSection = 2000;

    static ReportPdf()
    {
        // Gratuita para organização com faturamento anual abaixo de US$ 1 milhão (docs/backend/10-relatorios.md).
        Settings.License = LicenseType.Community;
        // Um emoji num relato não pode impedir o PDF: sai um quadrado no lugar.
        Settings.ThrowOnMissingTextGlyphs = false;
    }

    public static async Task<byte[]> RenderAsync(
        ReportDocument document, ReportPdfQueue queue, CancellationToken cancellationToken)
    {
        using var turn = await queue.EnterAsync(cancellationToken);
        return Document.Create(container => container.Page(page => Compose(page, document))).GeneratePdf();
    }

    private static void Compose(PageDescriptor page, ReportDocument document)
    {
        page.Size(PageSizes.A4);
        page.Margin(40);
        page.DefaultTextStyle(style => style.FontSize(10));
        page.Content().Column(column =>
        {
            column.Spacing(14);
            column.Item().Element(container => Header(container, document));
            foreach (var block in document.Blocks)
            {
                column.Item().Element(container => Block(container, block, document));
            }
        });
        page.Footer().PaddingTop(8).DefaultTextStyle(style => style.FontSize(8)).Column(column =>
        {
            column.Item().Text(document.Conference);
            column.Item().Text(ReportDocument.Disclaimer);
            column.Item().AlignRight().Text(text =>
            {
                text.CurrentPageNumber();
                text.Span(" de ");
                text.TotalPages();
            });
        });
    }

    private static void Header(IContainer container, ReportDocument document) => container.Column(column =>
    {
        var header = document.Header;
        column.Item().Text(document.Title).FontSize(18).Bold();
        column.Item().Text($"{header.Name}, {header.Age} anos").FontSize(12);
        column.Item().Text($"Condições: {List(header.Conditions)}");
        column.Item().Text($"Alergias: {List(header.Allergies)}");
        column.Item().Text(
            $"Período: {ReportDocument.Date(document.From)} a {ReportDocument.Date(document.To)}, "
            + $"no {ZoneName(document.TimeZone)}");
        column.Item().Text(
            $"Gerado por {document.GeneratedBy} em "
            + $"{PatientTime.DayAndTime(document.GeneratedAt, document.TimeZone)}");
        if (document.Incomplete)
        {
            column.Item().Text("Relatório incompleto").Bold();
        }
    });

    private static string List(string[] values) => values.Length == 0 ? "nada informado" : string.Join(", ", values);

    private static void Block(IContainer container, ReportBlock block, ReportDocument document) =>
        // O título não fica sozinho no pé da página, longe do gráfico.
        container.EnsureSpace(170).Column(column =>
        {
            column.Spacing(4);
            column.Item().BorderBottom(1).PaddingBottom(2).Text(block.Title).FontSize(13).Bold();
            foreach (var sentence in block.Sentences)
            {
                column.Item().Text(sentence.Text);
            }

            foreach (var fact in block.Facts)
            {
                column.Item().Text($"{fact.Label}: {fact.Value}");
            }

            foreach (var chart in block.Charts)
            {
                Chart(column, chart, document.TimeZone);
            }

            Items(column, block.Items, document.TimeZone);

            foreach (var quote in block.Quotes)
            {
                Quote(column, quote, document.TimeZone);
            }

            if (block.Key == "questions")
            {
                Questions(column, document.Questions);
            }
            else if (block is { Sentences: [], Facts: [], Charts: [], Items: [], Quotes: [] })
            {
                column.Item().Text(
                    block.Key == FamilySections.SensitiveKey ? "Nada marcado." : "Sem registros neste período.");
            }
        });

    private static string ZoneName(string timeZoneId) => timeZoneId switch
    {
        "America/Sao_Paulo" or "America/Bahia" or "America/Fortaleza" or "America/Recife" or "America/Maceio"
            or "America/Belem" or "America/Araguaina" or "America/Santarem" => "horário de Brasília",
        "America/Manaus" or "America/Porto_Velho" or "America/Boa_Vista" or "America/Cuiaba"
            or "America/Campo_Grande" => "horário do Amazonas",
        "America/Rio_Branco" or "America/Eirunepe" => "horário do Acre",
        "America/Noronha" => "horário de Fernando de Noronha",
        _ => $"horário de {timeZoneId}",
    };

    private static void Chart(ColumnDescriptor column, ReportChart chart, string timeZone) =>
        column.Item().PaddingTop(6).ShowEntire().Column(figure =>
        {
            figure.Item().Text(ReportPdfChart.Caption(chart));
            figure.Item().Svg(ReportPdfChart.Svg(chart, timeZone));
        });

    private static void Items(ColumnDescriptor column, ReportItem[] items, string timeZone)
    {
        foreach (var item in items.Take(MaxItemsPerSection))
        {
            column.Item().Text($"{PatientTime.DayAndTime(item.At, timeZone)} · {item.Text} ({item.By})");
        }

        if (items.Length > MaxItemsPerSection)
        {
            column.Item().Text($"Outros {items.Length - MaxItemsPerSection} itens não entraram neste PDF.");
        }
    }

    private static void Quote(ColumnDescriptor column, ReportQuote quote, string timeZone) =>
        column.Item().BorderLeft(2).PaddingLeft(8).Column(citation =>
        {
            citation.Item().Text(quote.Text);
            var involved = quote.Involved is null ? "" : $" · Envolvidos: {quote.Involved}";
            citation.Item().Text($"{quote.By}, {PatientTime.DayAndTime(quote.At, timeZone)}{involved}").FontSize(8);
        });

    private static void Questions(ColumnDescriptor column, string[] questions)
    {
        if (questions.Length == 0)
        {
            column.Item().Text("Nenhuma pergunta anotada.");
        }

        foreach (var question in questions)
        {
            column.Item().Text($"• {question}");
        }
    }
}
