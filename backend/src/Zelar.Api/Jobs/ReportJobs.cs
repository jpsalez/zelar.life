using Microsoft.EntityFrameworkCore;
using Zelar.Api.Data;

namespace Zelar.Api.Jobs;

public static class ReportJobs
{
    /// <summary>
    /// Relatórios ficam 12 meses (contrato 9.4), com o texto e os links deles, que saem em cascata. A auditoria
    /// fica.
    /// </summary>
    public static Task PurgeAsync(ZelarDbContext database, DateTimeOffset now, CancellationToken cancellationToken) =>
        database.Reports.Where(report => report.ExpiresAt <= now).ExecuteDeleteAsync(cancellationToken);
}
