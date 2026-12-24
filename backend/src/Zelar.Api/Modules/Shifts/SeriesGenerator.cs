using Microsoft.EntityFrameworkCore;
using Zelar.Api.Common;
using Zelar.Api.Data;
using Zelar.Api.Modules.Patients;

namespace Zelar.Api.Modules.Shifts;

/// <summary>Cria os turnos de uma série até 90 dias à frente, ao salvar e no job.</summary>
public static class SeriesGenerator
{
    public const int HorizonDays = 90;

    /// <param name="skippedDays">Dias que não ganham turno.</param>
    /// <returns>Os turnos criados e se algum dia ficou de fora por a pessoa já estar escalada.</returns>
    public static async Task<(List<Shift> Added, bool Clashed)> GenerateAsync(
        ZelarDbContext database, ShiftSeries series, Patient patient, DateTimeOffset now,
        CancellationToken cancellationToken, IReadOnlySet<DateOnly>? skippedDays = null)
    {
        var today = PatientTime.ToDate(now, patient.TimeZone);
        var (from, to) = (series.GeneratedThrough.AddDays(1), today.AddDays(HorizonDays));
        // A véspera ainda pode ter um noturno em andamento.
        var yesterday = today.AddDays(-1);
        var taken = await TakenAsync(database, patient.Id, series.CaregiverUserId, now, cancellationToken);
        var (added, clashed) = (new List<Shift>(), false);
        foreach (var date in series.DatesBetween(from > yesterday ? from : yesterday, to))
        {
            var start = PatientTime.ToInstant(date, series.StartTime, patient.TimeZone);
            var period = new TimeRange(start, start.AddMinutes(series.DurationMinutes));
            if (period.End <= now || skippedDays?.Contains(date) == true)
            {
                continue;
            }

            if (taken.Any(period.Overlaps))
            {
                clashed = true;
                continue;
            }

            added.Add(NewShift(series, date, period, now));
        }

        database.AddRange(added);
        // Só avança: recuar faria o job criar de novo um dia que já existe.
        if (to > series.GeneratedThrough)
        {
            series.GeneratedThrough = to;
        }

        return (added, clashed);
    }

    /// <summary>Os horários em que a pessoa já está escalada com o paciente.</summary>
    public static async Task<List<TimeRange>> TakenAsync(
        ZelarDbContext database, Guid patientId, Guid userId, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var since = now.AddDays(-1);
        return await database.Shifts
            .Where(shift => shift.PatientId == patientId && shift.UserId == userId && shift.CanceledAt == null
                && shift.PlannedEnd > since)
            .Select(shift => new TimeRange(shift.PlannedStart!.Value, shift.PlannedEnd!.Value))
            .ToListAsync(cancellationToken);
    }

    private static Shift NewShift(ShiftSeries series, DateOnly date, TimeRange period, DateTimeOffset now) => new()
    {
        Id = Guid.CreateVersion7(),
        PatientId = series.PatientId,
        UserId = series.CaregiverUserId,
        SeriesId = series.Id,
        LocalDate = date,
        PlannedStart = period.Start,
        PlannedEnd = period.End,
        // Quem se escala já confirma.
        ConfirmedAt = series.CaregiverUserId == series.CreatedByUserId ? now : null,
        Note = series.Note,
        AgreementOnFile = series.AgreementOnFile,
        UpdatedAt = now,
    };
}
