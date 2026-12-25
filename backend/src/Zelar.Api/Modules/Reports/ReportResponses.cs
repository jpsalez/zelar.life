using Microsoft.EntityFrameworkCore;
using Zelar.Api.Data;

namespace Zelar.Api.Modules.Reports;

/// <summary>O relatório como a API o mostra, com os nomes e o link ativo.</summary>
public class ReportResponses(ZelarDbContext database, ReportLinkTokens tokens, TimeProvider clock)
{
    public async Task<ReportResponse> OfAsync(Report report, CancellationToken cancellationToken)
    {
        var names = await database.Users
            .Where(user => user.Id == report.CreatedByUserId || user.Id == report.ReviewedByUserId)
            .ToDictionaryAsync(user => user.Id, user => user.Name, cancellationToken);
        var now = clock.GetUtcNow();
        var link = await database.ReportLinks.AsNoTracking().SingleOrDefaultAsync(
            entity => entity.ReportId == report.Id && entity.RevokedAt == null && entity.ExpiresAt > now,
            cancellationToken);
        return ReportResponse.Of(
            report, names[report.CreatedByUserId],
            report.ReviewedByUserId is { } reviewer ? names[reviewer] : null,
            link is null ? null : new(tokens.Url(link.Id), link.ExpiresAt));
    }
}
