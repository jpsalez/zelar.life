using Microsoft.EntityFrameworkCore;
using Zelar.Api.Common;
using Zelar.Api.Data;
using Zelar.Api.Modules.Team;

namespace Zelar.Api.Modules.Reports;

/// <summary>O link de 7 dias. Há no máximo um ativo por relatório.</summary>
public static class ReportLinks
{
    private static readonly TimeSpan Lifetime = TimeSpan.FromDays(7);

    /// <summary>Criar de novo cancela o anterior.</summary>
    public static async Task<ReportResponse> CreateAsync(
        ZelarDbContext database, ReportResponses responses, Guid userId, Guid reportId, DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        await using var transaction = await database.Database.BeginTransactionAsync(cancellationToken);
        var (report, _) = await ReportQueries.LockAsync(database, userId, reportId, cancellationToken);
        ReportReview.Reviewed(report);
        await PatientAccess.RequireConsentAsync(
            database, report.PatientId, cancellationToken,
            "Sem consentimento ativo, o relatório não pode ser compartilhado por link.");
        await RevokeOfReportAsync(database, report, userId, now, cancellationToken);
        // Antes do novo: só pode haver um link sem cancelamento.
        await database.SaveChangesAsync(cancellationToken);

        var expiresAt = now + Lifetime;
        var link = new ReportLink
        {
            ReportId = report.Id,
            CreatedByUserId = userId,
            CreatedAt = now,
            ExpiresAt = expiresAt < report.ExpiresAt ? expiresAt : report.ExpiresAt,
        };
        database.Add(link);
        database.AddAudit(
            report.PatientId, userId, "create", nameof(ReportLink), link.Id, now,
            after: new { reportId, link.ExpiresAt });
        await database.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return await responses.OfAsync(report, cancellationToken);
    }

    public static async Task<ReportResponse> RevokeAsync(
        ZelarDbContext database, ReportResponses responses, Guid userId, Guid reportId, DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        await using var transaction = await database.Database.BeginTransactionAsync(cancellationToken);
        var (report, _) = await ReportQueries.LockAsync(database, userId, reportId, cancellationToken);
        await RevokeOfReportAsync(database, report, userId, now, cancellationToken);
        await database.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return await responses.OfAsync(report, cancellationToken);
    }

    /// <summary>Com o paciente travado; quem chama grava. Vale para todo cancelamento abaixo.</summary>
    public static Task RevokeOfReportAsync(
        ZelarDbContext database, Report report, Guid actorId, DateTimeOffset now,
        CancellationToken cancellationToken) =>
        RevokeAsync(
            database, database.ReportLinks.Where(link => link.ReportId == report.Id), report.PatientId, actorId,
            now, cancellationToken);

    /// <summary>Consentimento retirado: nenhum dado de saúde continua à vista sem login.</summary>
    public static Task RevokeOfPatientAsync(
        ZelarDbContext database, Guid patientId, Guid actorId, DateTimeOffset now,
        CancellationToken cancellationToken) =>
        RevokeAsync(
            database,
            database.ReportLinks.Where(link => database.Reports.Any(
                report => report.Id == link.ReportId && report.PatientId == patientId)),
            patientId, actorId, now, cancellationToken);

    /// <summary>Os links criados por quem, com estes papéis, deixou de alcançar o relatório (contrato 9.2).</summary>
    public static Task RevokeLostAsync(
        ZelarDbContext database, Guid patientId, Guid userId, Role[] roles, Guid actorId, DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        var reached = database.Reports.Where(ReportQueries.ReachedBy(userId, roles));
        return RevokeAsync(
            database,
            database.ReportLinks.Where(link => link.CreatedByUserId == userId
                && database.Reports.Any(report => report.Id == link.ReportId && report.PatientId == patientId)
                && !reached.Any(report => report.Id == link.ReportId)),
            patientId, actorId, now, cancellationToken);
    }

    private static async Task RevokeAsync(
        ZelarDbContext database, IQueryable<ReportLink> links, Guid patientId, Guid actorId, DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        foreach (var link in await links.Where(link => link.RevokedAt == null).ToListAsync(cancellationToken))
        {
            link.RevokedAt = now;
            database.AddAudit(
                patientId, actorId, "revoke", nameof(ReportLink), link.Id, now, after: new { link.ReportId });
        }
    }
}
