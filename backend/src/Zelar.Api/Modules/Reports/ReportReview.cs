using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Zelar.Api.Common;
using Zelar.Api.Data;

namespace Zelar.Api.Modules.Reports;

/// <summary>"Li e conferi" (contrato 9.2): congela o que o PDF e o link mostram.</summary>
public static class ReportReview
{
    public static async Task<ReportResponse> ConfirmAsync(
        ZelarDbContext database, ReportResponses responses, Guid userId, Guid reportId, uint version,
        DateTimeOffset now, CancellationToken cancellationToken)
    {
        await using var transaction = await database.Database.BeginTransactionAsync(cancellationToken);
        var (report, patient) = await ReportQueries.LockAsync(database, userId, reportId, cancellationToken);
        // Repetir o pedido não troca quem conferiu nem quando.
        if (report.ReviewedAt is not null)
        {
            return await responses.OfAsync(report, cancellationToken);
        }

        if (report.Version != version)
        {
            throw new ApiError(
                409, "conflict", "Alguém alterou isto antes de você.",
                await responses.OfAsync(report, cancellationToken));
        }

        var names = await database.Users
            .Where(user => user.Id == userId || user.Id == report.CreatedByUserId)
            .ToDictionaryAsync(user => user.Id, user => user.Name, cancellationToken);
        var document = new ReportDocument(
            report.Type, report.From, report.To, patient.TimeZone, patient.Nickname, report.Header,
            ReportDocument.Kept(report.Blocks), report.Questions, report.WithoutAi, report.Incomplete,
            names[report.CreatedByUserId], report.CreatedAt, names[userId], now);
        (report.ReviewedByUserId, report.ReviewedAt) = (userId, now);
        report.Snapshot = JsonSerializer.Serialize(document, ApiJson.Options);
        database.AddAudit(report.PatientId, userId, "review", nameof(Report), report.Id, now);
        await database.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return await responses.OfAsync(report, cancellationToken);
    }

    /// <summary>Só o conferido sai em PDF ou link.</summary>
    public static ReportDocument Reviewed(Report report) => report.Snapshot is { } snapshot
        ? JsonSerializer.Deserialize<ReportDocument>(snapshot, ApiJson.Options)!
        : throw new ApiError(409, "review_required", "Marque \"Li e conferi\" antes de baixar ou criar o link.");
}
