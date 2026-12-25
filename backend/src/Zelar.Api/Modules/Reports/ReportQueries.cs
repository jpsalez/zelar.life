using System.Linq.Expressions;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Zelar.Api.Common;
using Zelar.Api.Data;
using Zelar.Api.Modules.Patients;
using Zelar.Api.Modules.Records;
using Zelar.Api.Modules.Team;

namespace Zelar.Api.Modules.Reports;

public static class ReportQueries
{
    /// <summary>
    /// Os relatórios que a pessoa alcança com estes papéis: o responsável, todos; o familiar, os que gerou como
    /// familiar; o cuidador, nenhum.
    /// </summary>
    public static Expression<Func<Report, bool>> ReachedBy(Guid userId, Role[] roles)
    {
        var all = roles.Contains(Role.Responsible);
        var family = roles.Contains(Role.Family);
        return report => all || (family && report.CreatedByUserId == userId && !report.ByResponsible);
    }

    /// <summary>O que a pessoa não alcança é 404.</summary>
    public static async Task<Report> FindAsync(
        ZelarDbContext database, Guid userId, Guid reportId, CancellationToken cancellationToken)
    {
        var patientId = await PatientOfAsync(database, reportId, cancellationToken);
        var roles = await PatientAccess.RolesAsync(database, userId, patientId, cancellationToken);
        return await database.Reports.Where(ReachedBy(userId, roles))
            .SingleOrDefaultAsync(report => report.Id == reportId, cancellationToken) ?? throw ApiError.NotFound();
    }

    private static async Task<Guid> PatientOfAsync(
        ZelarDbContext database, Guid reportId, CancellationToken cancellationToken) =>
        await database.Reports.Where(report => report.Id == reportId)
            .Select(report => (Guid?)report.PatientId)
            .SingleOrDefaultAsync(cancellationToken) ?? throw ApiError.NotFound();

    /// <summary>
    /// Para escrever: trava o paciente e só então lê o relatório. Precisa de uma transação aberta.
    /// </summary>
    public static async Task<(Report Report, Patient Patient)> LockAsync(
        ZelarDbContext database, Guid userId, Guid reportId, CancellationToken cancellationToken)
    {
        var patientId = await PatientOfAsync(database, reportId, cancellationToken);
        var patient = await PatientAccess.LockAsync(
            database, userId, patientId, Permission.View, cancellationToken);
        return (await FindAsync(database, userId, reportId, cancellationToken), patient);
    }

    /// <summary>Do mais novo para o mais antigo.</summary>
    public static async Task<ReportSummary[]> ListAsync(
        ZelarDbContext database, Guid userId, Guid patientId, DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        var roles = await PatientAccess.RolesAsync(database, userId, patientId, cancellationToken);
        return await (
            from report in database.Reports.Where(ReachedBy(userId, roles))
            where report.PatientId == patientId
            join user in database.Users on report.CreatedByUserId equals user.Id
            orderby report.CreatedAt descending, report.Id descending
            select new ReportSummary(
                report.Id, report.Type, report.From, report.To, user.Name, report.CreatedAt, report.ReviewedAt,
                database.ReportLinks
                    .Where(link => link.ReportId == report.Id && link.RevokedAt == null && link.ExpiresAt > now)
                    .Max(link => (DateTimeOffset?)link.ExpiresAt)))
            .ToArrayAsync(cancellationToken);
    }

    /// <summary>
    /// Os relatos do período que este relatório pode citar: o de um familiar, só os dele, mesmo quando quem edita é o
    /// responsável.
    /// </summary>
    public static async Task<AccountResponse[]> SelectableAccountsAsync(
        ZelarDbContext database, Report report, CancellationToken cancellationToken)
    {
        if (report.Type != ReportType.Family)
        {
            throw RecordRules.Invalid("Só o relatório para a família leva relatos.");
        }

        var timeZone = await database.Patients
            .Where(patient => patient.Id == report.PatientId)
            .Select(patient => patient.TimeZone)
            .SingleAsync(cancellationToken);
        var range = ReportPeriod.Of(report.From, report.To, timeZone).Range;
        return await AccountRules.ListAsync(
            database, report.PatientId, report.ByResponsible ? null : report.CreatedByUserId, range.Start, range.End,
            cancellationToken);
    }

    public static async Task<ExportedReport[]> ExportAsync(
        ZelarDbContext database, Guid patientId, CancellationToken cancellationToken)
    {
        var reports = await database.Reports.AsNoTracking()
            .Where(report => report.PatientId == patientId)
            .OrderBy(report => report.CreatedAt).ThenBy(report => report.Id)
            .ToListAsync(cancellationToken);
        var links = await (
            from link in database.ReportLinks.AsNoTracking()
            join report in database.Reports on link.ReportId equals report.Id
            where report.PatientId == patientId
            join user in database.Users on link.CreatedByUserId equals user.Id
            orderby link.CreatedAt, link.Id
            select new { link, user.Name })
            .ToListAsync(cancellationToken);
        Guid[] userIds =
        [
            .. reports.Select(report => report.CreatedByUserId),
            .. reports.Select(report => report.ReviewedByUserId).OfType<Guid>(),
        ];
        var names = await database.Users.Where(user => userIds.Contains(user.Id))
            .ToDictionaryAsync(user => user.Id, user => user.Name, cancellationToken);
        return
        [
            .. reports.Select(report => new ExportedReport(
                ReportResponse.Of(
                    report, names[report.CreatedByUserId],
                    report.ReviewedByUserId is { } reviewer ? names[reviewer] : null, link: null),
                report.Sources,
                report.AiDraft is { } draft ? JsonSerializer.Deserialize<JsonElement>(draft) : null,
                [
                    .. links.Where(row => row.link.ReportId == report.Id).Select(row => new ExportedReportLink(
                        row.Name, row.link.CreatedAt, row.link.ExpiresAt, row.link.RevokedAt)),
                ])),
        ];
    }
}
