using Microsoft.EntityFrameworkCore;
using Zelar.Api.Common;
using Zelar.Api.Data;
using Zelar.Api.Modules.Patients;

namespace Zelar.Api.Modules.Shifts;

public static class ShiftQueries
{
    private const int FirstSyncPastDays = 7;
    private const int FirstSyncNextDays = 7;

    public static async Task<ShiftResponse> ResponseAsync(
        ZelarDbContext database, Shift shift, DateTimeOffset now, CancellationToken cancellationToken) =>
        (await ResponsesAsync(database, [shift], now, cancellationToken))[0];

    /// <summary>
    /// Sem cursor, os dos 7 dias anteriores aos 7 seguintes; com ele, o que mudou. Quem não vê a escala completa só
    /// recebe os próprios (contrato 5.5).
    /// </summary>
    public static async Task<ShiftResponse[]> ChangedAsync(
        ZelarDbContext database, Guid viewerId, Patient patient, DateTimeOffset? cursor, DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        var shifts = database.Shifts.AsNoTracking().Where(shift => shift.PatientId == patient.Id);
        var roles = await PatientAccess.RolesAsync(database, viewerId, patient.Id, cancellationToken);
        if (!PatientAccess.Allows(roles, Permission.ViewFullSchedule))
        {
            shifts = shifts.Where(shift => shift.UserId == viewerId);
        }

        if (cursor?.ToUniversalTime() is { } since)
        {
            shifts = shifts.Where(shift => shift.UpdatedAt >= since);
        }
        else
        {
            var today = PatientTime.ToDate(now, patient.TimeZone);
            var (first, last) = (today.AddDays(-FirstSyncPastDays), today.AddDays(FirstSyncNextDays));
            shifts = shifts.Where(shift => shift.LocalDate >= first && shift.LocalDate <= last);
        }

        return await LoadAsync(database, shifts, now, cancellationToken);
    }

    /// <summary>Todos os do paciente, para a exportação dos dados.</summary>
    public static Task<ShiftResponse[]> ExportAsync(
        ZelarDbContext database, Guid patientId, DateTimeOffset now, CancellationToken cancellationToken) =>
        LoadAsync(database, database.Shifts.Where(shift => shift.PatientId == patientId), now, cancellationToken);

    private static async Task<ShiftResponse[]> LoadAsync(
        ZelarDbContext database, IQueryable<Shift> shifts, DateTimeOffset now, CancellationToken cancellationToken) =>
        await ResponsesAsync(
            database,
            await shifts.OrderBy(shift => shift.LocalDate).ThenBy(shift => shift.Id).ToListAsync(cancellationToken),
            now, cancellationToken);

    public static async Task<ShiftResponse[]> ResponsesAsync(
        ZelarDbContext database, IReadOnlyCollection<Shift> shifts, DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        var userIds = shifts.Select(shift => shift.UserId).Distinct().ToList();
        var names = await database.Users
            .Where(user => userIds.Contains(user.Id))
            .ToDictionaryAsync(user => user.Id, user => user.Name, cancellationToken);
        var seriesIds = shifts.Select(shift => shift.SeriesId).Distinct().ToList();
        var series = await database.ShiftSeries
            .AsNoTracking()
            .Where(entity => seriesIds.Contains(entity.Id))
            .ToDictionaryAsync(entity => entity.Id, cancellationToken);
        return [.. shifts.Select(shift => ShiftResponse.From(
            shift, names[shift.UserId], series.GetValueOrDefault(shift.SeriesId ?? Guid.Empty), now))];
    }
}
