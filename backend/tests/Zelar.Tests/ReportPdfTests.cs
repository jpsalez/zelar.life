using Zelar.Api.Modules.Reports;

namespace Zelar.Tests;

public class ReportPdfTests
{
    [Fact]
    public async Task Secao_para_em_2000_itens_e_diz_quantos_ficaram_de_fora()
    {
        var at = new DateTimeOffset(2030, 1, 1, 12, 0, 0, TimeSpan.Zero);
        ReportItem[] items = [.. Enumerable.Range(1, 2005).Select(i => new ReportItem(at, $"item{i};", "Ana", []))];
        var document = new ReportDocument(
            ReportType.Doctor, new(2030, 1, 1), new(2030, 1, 7), "America/Sao_Paulo", "Dona Maria",
            new("Maria", 87, [], []), [new("medication", "Medicação") { Items = items }], [], true, false, "Ana",
            at, "Ana", at);

        var pdf = PdfText.Of(await ReportPdf.RenderAsync(
            document, new ReportPdfQueue(), TestContext.Current.CancellationToken)).Replace("\n", "");

        Assert.Contains("item2000;", pdf);
        Assert.DoesNotContain("item2001;", pdf);
        Assert.Contains("Outros 5 itens não entraram neste PDF.", pdf);
    }
}
