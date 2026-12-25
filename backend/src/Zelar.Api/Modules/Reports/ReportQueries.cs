using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Zelar.Api.Common;
using Zelar.Api.Data;
using Zelar.Api.Modules.Records;
using Zelar.Api.Modules.Team;

namespace Zelar.Api.Modules.Reports;

public static class ReportQueries
{
    /// <summary>
    /// O relatório que a pessoa alcança: o responsável, todos; o familiar, os que gerou como familiar. O resto é
    /// 404, inclusive para quem ficou só como cuidador.
    /// </summary>
    public static async Task<Report> FindAsync(
        ZelarDbContext database, Guid userId, Guid reportId, CancellationToken cancellationToken)
    {
        var report = await database.Reports.SingleOrDefaultAsync(
            entity => entity.Id == reportId, cancellationToken) ?? throw ApiError.NotFound();
        var roles = await PatientAccess.RolesAsync(database, userId, report.PatientId, cancellationToken);
        var own = report.CreatedByUserId == userId && !report.ByResponsible && roles.Contains(Role.Family);
        return own || roles.Contains(Role.Responsible) ? report : throw ApiError.NotFound();
    }

    public static async Task<ReportResponse> ResponseAsync(
        ZelarDbContext database, Report report, CancellationToken cancellationToken) =>
        ReportResponse.Of(report, await database.Users
            .Where(user => user.Id == report.CreatedByUserId)
            .Select(user => user.Name)
            .SingleAsync(cancellationToken));

    /// <summary>Do mais novo para o mais antigo.</summary>
    public static async Task<ReportSummary[]> ListAsync(
        ZelarDbContext database, Guid userId, Guid patientId, CancellationToken cancellationToken)
    {
        var roles = await PatientAccess.RolesAsync(database, userId, patientId, cancellationToken);
        var all = roles.Contains(Role.Responsible);
        return await (
            from report in database.Reports
            where report.PatientId == patientId
                && (all || (report.CreatedByUserId == userId && !report.ByResponsible))
            join user in database.Users on report.CreatedByUserId equals user.Id
            orderby report.CreatedAt descending, report.Id descending
            select new ReportSummary(report.Id, report.Type, report.From, report.To, user.Name, report.CreatedAt))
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
        var rows = await (
            from report in database.Reports.AsNoTracking()
            where report.PatientId == patientId
            join user in database.Users on report.CreatedByUserId equals user.Id
            orderby report.CreatedAt, report.Id
            select new { report, user.Name })
            .ToListAsync(cancellationToken);
        return [.. rows.Select(row => new ExportedReport(
            ReportResponse.Of(row.report, row.Name), row.report.Sources,
            row.report.AiDraft is { } draft ? JsonSerializer.Deserialize<JsonElement>(draft) : null))];
    }
}
