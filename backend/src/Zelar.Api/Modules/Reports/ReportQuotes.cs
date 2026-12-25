using Microsoft.EntityFrameworkCore;
using Zelar.Api.Data;
using Zelar.Api.Modules.Records;

namespace Zelar.Api.Modules.Reports;

/// <summary>Os relatos citados num relatório: as citações, as fontes delas e os ids marcados andam juntos.</summary>
public static class ReportQuotes
{
    public static void Mark(Report report, AccountResponse[] chosen)
    {
        SourceRecord[] sources =
            [.. chosen.Select(account => new SourceRecord(account.Id, account.At, account.Author, account.Text))];
        ReportQuote[] quotes = [.. chosen.Select(account => new ReportQuote(
            account.At, account.Text, account.Involved, account.Author, [account.Id]))];
        Replace(report, sources, quotes, [.. chosen.Select(account => account.Id)]);
    }

    /// <summary>
    /// O relato apagado ou corrigido sai dos relatórios ainda não conferidos; o corrigido pode ser marcado de novo.
    /// Chamada com o paciente travado; quem chama grava.
    /// </summary>
    public static async Task UnmarkAsync(
        ZelarDbContext database, Account account, CancellationToken cancellationToken)
    {
        var reports = await database.Reports
            .Where(report => report.PatientId == account.PatientId && report.Type == ReportType.Family
                && report.ReviewedAt == null)
            .ToListAsync(cancellationToken);
        foreach (var report in reports.Where(report => report.AccountIds.Contains(account.Id)))
        {
            var quotes = report.Blocks.SelectMany(block => block.Quotes)
                .Where(quote => !quote.Sources.Contains(account.Id));
            Replace(
                report,
                [.. report.Sources.Where(source => source.Id != account.Id && report.AccountIds.Contains(source.Id))],
                [.. quotes], [.. report.AccountIds.Where(id => id != account.Id)]);
        }
    }

    /// <param name="sources">As dos relatos; as dos registros ficam como estão.</param>
    private static void Replace(Report report, SourceRecord[] sources, ReportQuote[] quotes, Guid[] accountIds)
    {
        report.Sources =
            [.. report.Sources.Where(source => !report.AccountIds.Contains(source.Id)), .. sources];
        report.Blocks =
        [
            .. report.Blocks.Select(block => block.Key == FamilySections.SensitiveKey
                ? block with { Quotes = quotes }
                : block),
        ];
        report.AccountIds = accountIds;
    }
}
