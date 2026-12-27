using Microsoft.EntityFrameworkCore;
using Zelar.Api.Common;
using Zelar.Api.Data;
using Zelar.Api.Modules.Patients;
using Zelar.Api.Modules.Team;

namespace Zelar.Api.Modules.Shifts;

/// <summary>Junta o que os avisos de uma entrada precisam. Só lê.</summary>
public static class ShiftCheck
{
    private const int SeriesDays = 8 * 7;

    /// <summary>Alcança a semana inteira e o descanso em volta dos horários avaliados.</summary>
    private static readonly TimeSpan Reach = TimeSpan.FromDays(7);

    /// <param name="editedId">Na edição, o turno que a entrada substitui.</param>
    public static async Task<ShiftWarning[]> WarningsAsync(
        ZelarDbContext database, Guid actorId, Guid patientId, ShiftInput input, Guid? editedId, Scope scope,
        DateTimeOffset now, CancellationToken cancellationToken)
    {
        ScheduleRules.Check(input);
        // Sem isto, os avisos revelariam a agenda de quem não cuida do paciente.
        var roles = await ScheduleWriter.RequireMemberAsync(
            database, patientId, input.CaregiverId, cancellationToken);
        var patient = await database.Patients.SingleAsync(entity => entity.Id == patientId, cancellationToken);
        List<Guid> replaced = [];
        IReadOnlySet<DateOnly> removedDays = new HashSet<DateOnly>();
        if (editedId is { } id)
        {
            var edited = await ScheduleWriter.FindAsync(database, patientId, id, cancellationToken);
            input = ScheduleRules.ForScope(input, edited, scope);
            (replaced, removedDays) = await CutByEditAsync(database, edited, scope, now, cancellationToken);
        }

        var added = Periods(input, patient, actorId, now, removedDays);
        if (added.Count == 0)
        {
            return [];
        }

        // De outros pacientes, só o que quem consulta já vê como responsável.
        var visible = ScheduleQueries.PatientsWhereResponsible(database, actorId);
        var around = new TimeRange(added[0].Start - Reach, added[^1].End + Reach);
        var shifts = await database.Shifts
            .AsNoTracking()
            .Where(shift => !replaced.Contains(shift.Id) && visible.Contains(shift.PatientId)
                && (shift.UserId == input.CaregiverId || shift.PatientId == patientId))
            .Within(around)
            .ToListAsync(cancellationToken);
        var warnings = ShiftWarnings.For(
            input, added,
            [.. shifts.Where(shift => shift.UserId == input.CaregiverId && shift.PlannedStart != null)
                .Select(shift => shift.PeriodAt(now))],
            [.. shifts.Where(shift => shift.UserId != input.CaregiverId).Select(shift => shift.PeriodAt(now))],
            patient.TimeZone);
        // Os avisos de jornada são de quem trabalha com isso.
        return Membership.IsProfessional(roles)
            ? warnings
            : [.. warnings.Where(warning => warning == ShiftWarning.Overlap)];
    }

    /// <summary>Os horários ainda por vir que a entrada criaria; de uma série, os das próximas 8 semanas.</summary>
    private static List<TimeRange> Periods(
        ShiftInput input, Patient patient, Guid actorId, DateTimeOffset now, IReadOnlySet<DateOnly> removedDays)
    {
        if (input.Repeat is NoRepeat)
        {
            return input.End > now ? [new(input.Start.ToUniversalTime(), input.End.ToUniversalTime())] : [];
        }

        var series = ShiftSeries.From(input, patient, actorId, now);
        var yesterday = PatientTime.ToDate(now, patient.TimeZone).AddDays(-1);
        var from = series.FirstDate > yesterday ? series.FirstDate : yesterday;
        return [.. series.DatesBetween(from, from.AddDays(SeriesDays - 1))
            .Where(date => !removedDays.Contains(date))
            .Select(date => series.PeriodOn(date, patient.TimeZone))
            .Where(period => period.End > now)];
    }

    /// <summary>Os turnos que a edição substitui e os dias da série que ela não recria.</summary>
    private static async Task<(List<Guid> Replaced, IReadOnlySet<DateOnly> RemovedDays)> CutByEditAsync(
        ZelarDbContext database, Shift edited, Scope scope, DateTimeOffset now, CancellationToken cancellationToken)
    {
        if (edited.SeriesId is not { } seriesId || scope == Scope.This)
        {
            return ([edited.Id], new HashSet<DateOnly>());
        }

        var replaced = await database.Shifts
            .Where(shift => shift.SeriesId == seriesId && shift.LocalDate >= edited.LocalDate
                && shift.StartedAt == null && shift.PlannedEnd > now)
            .Select(shift => shift.Id)
            .ToListAsync(cancellationToken);
        var removedDays = await ScheduleWriter.CanceledDaysAsync(
            database, seriesId, edited.LocalDate, cancellationToken);
        return (replaced, removedDays);
    }
}
