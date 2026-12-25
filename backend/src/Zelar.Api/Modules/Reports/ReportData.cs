using Microsoft.EntityFrameworkCore;
using Zelar.Api.Common;
using Zelar.Api.Data;
using Zelar.Api.Modules.Patients;
using Zelar.Api.Modules.Plan;
using Zelar.Api.Modules.Records;
using Zelar.Api.Modules.Shifts;
using Zelar.Api.Modules.Team;

namespace Zelar.Api.Modules.Reports;

/// <param name="Range">Da meia-noite de <paramref name="From"/> à que encerra <paramref name="To"/>.</param>
public record ReportPeriod(DateOnly From, DateOnly To, TimeRange Range, string TimeZone)
{
    public static ReportPeriod Of(DateOnly from, DateOnly to, string timeZone) =>
        new(from, to, ScheduleQueries.Days(from, to.AddDays(1), timeZone), timeZone);

    public bool Contains(DateTimeOffset instant) => instant >= Range.Start && instant < Range.End;
}

/// <summary>O que todas as seções leem, carregado uma vez.</summary>
public record ReportData(
    ZelarDbContext Database, Patient Patient, Guid ViewerId, Role[] Roles, ReportPeriod Period, DateTimeOffset Now,
    CareRecord[] Records, List<PlanItem> Items, IReadOnlyDictionary<Guid, string> Names)
{
    public static async Task<ReportData> LoadAsync(
        ZelarDbContext database, Patient patient, Guid viewerId, ReportPeriod period, DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        var roles = await PatientAccess.RolesAsync(database, viewerId, patient.Id, cancellationToken);
        var (from, to, range, _) = period;
        // Dose e ocorrência com hora são do dia previsto; o resto, do dia do fato.
        var records = await database.CareRecords
            .AsNoTracking()
            .Include(record => record.Edits)
            .Where(record => record.PatientId == patient.Id && record.DeletedAt == null
                && (record.ScheduledDate == null
                    ? record.At >= range.Start && record.At < range.End
                    : record.ScheduledDate >= from && record.ScheduledDate <= to))
            .OrderBy(record => record.At).ThenBy(record => record.Id)
            .ToArrayAsync(cancellationToken);
        var items = await PlanQueries.ItemsAsync(database, patient.Id, cancellationToken);
        // Inclusive quem já saiu, que continua com o nome.
        var names = await (
            from membership in database.Memberships
            where membership.PatientId == patient.Id
            join user in database.Users on membership.UserId equals user.Id
            select new { user.Id, user.Name })
            .ToDictionaryAsync(user => user.Id, user => user.Name, cancellationToken);
        return new(database, patient, viewerId, roles, period, now, records, items, names);
    }

    /// <summary>
    /// O que mais de uma pessoa registrou da mesma tarefa conta uma vez, pelo registro que decide a situação dela.
    /// </summary>
    public IEnumerable<CareRecord> OncePerTask() => Records
        .GroupBy(record => record.ScheduledTime is null
            ? (record.Id, default(DateOnly?), default(TimeOnly?))
            : (record.PlanItemId!.Value, record.ScheduledDate, record.ScheduledTime))
        .Select(task => DayTasks.Deciding([.. DayTasks.MainFirst(task)])!);

    /// <summary>Os registros feitos ou em parte, com o conteúdo de um tipo.</summary>
    /// <param name="records">Sem eles, um por tarefa.</param>
    public IEnumerable<(CareRecord Record, T Data)> Taken<T>(IEnumerable<CareRecord>? records = null)
        where T : RecordData =>
        (records ?? OncePerTask()).Where(record => RecordMarks.IsTaken(record.Status))
            .Select(record => (Record: record, Data: RecordText.Read(record) as T))
            .Where(entry => entry.Data is not null)
            .Select(entry => (entry.Record, entry.Data!));

    public DateOnly DayOf(CareRecord record) => record.ScheduledDate ?? PatientTime.ToDate(record.At, Period.TimeZone);
}
