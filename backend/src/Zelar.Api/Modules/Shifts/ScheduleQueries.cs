using Microsoft.EntityFrameworkCore;
using Zelar.Api.Common;
using Zelar.Api.Data;
using Zelar.Api.Modules.Patients;
using Zelar.Api.Modules.Records;
using Zelar.Api.Modules.Team;

namespace Zelar.Api.Modules.Shifts;

/// <summary>A escala, a agenda do cuidador e os pedidos. Nenhuma leitura grava.</summary>
public static class ScheduleQueries
{
    private const int MaxDays = 62;

    /// <summary>As datas da consulta: <c>from</c> entra e <c>to</c> não.</summary>
    public static (DateOnly From, DateOnly To) ParseDays(string from, string to, int maxDays = MaxDays)
    {
        var (first, end) = (RecordRules.ParseDate(from), RecordRules.ParseDate(to));
        return end > first && end.DayNumber - first.DayNumber <= maxDays
            ? (first, end)
            : throw RecordRules.Invalid($"Escolha um período de até {maxDays} dias.");
    }

    public static async Task<Schedule> ScheduleAsync(
        ZelarDbContext database, Guid patientId, DateOnly from, DateOnly to, DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        var patient = await database.Patients.SingleAsync(entity => entity.Id == patientId, cancellationToken);
        var shifts = await database.Shifts
            .Where(shift => shift.PatientId == patientId)
            .Within(Days(from, to, patient.TimeZone))
            .OrderBy(shift => shift.PlannedStart ?? shift.StartedAt).ThenBy(shift => shift.Id)
            .ToListAsync(cancellationToken);
        var windows = await PatientEndpoints.CoverageAsync(database, patientId, cancellationToken);
        var gaps = Coverage.Gaps(patient, windows, [.. shifts.Select(shift => shift.PeriodAt(now))], from, to);
        return new(
            await ShiftQueries.ResponsesAsync(database, shifts, now, cancellationToken), [.. gaps],
            [.. windows.Select(window => new CoverageData(
                window.Days, TimeText.Format(window.From), TimeText.Format(window.To)))]);
    }

    /// <summary>O intervalo cabe inteiro num vago, mesmo que atravesse a meia-noite.</summary>
    public static async Task<bool> IsVacantAsync(
        ZelarDbContext database, Patient patient, TimeRange period, DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        var from = PatientTime.ToDate(period.Start, patient.TimeZone);
        var to = PatientTime.ToDate(period.End, patient.TimeZone).AddDays(1);
        var gaps = await GapsAsync(database, patient, from, to, now, cancellationToken);
        return Coverage.Merge(gaps).Any(gap => gap.Contains(period));
    }

    /// <summary>O bloco vago que começa em <paramref name="start"/>, como o aviso o calculou.</summary>
    public static async Task<TimeRange> VacancyAsync(
        ZelarDbContext database, Guid patientId, DateTimeOffset start, DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        // Sem rastrear: quem travar o paciente depois precisa lê-lo de novo.
        var patient = await database.Patients.AsNoTracking()
            .SingleAsync(entity => entity.Id == patientId, cancellationToken);
        var today = PatientTime.ToDate(now, patient.TimeZone);
        var gaps = await GapsAsync(
            database, patient, today, today.AddDays(Coverage.UpcomingDays), now, cancellationToken);
        // O aviso guarda o início só até os segundos.
        return Coverage.Upcoming(gaps, now, patient.TimeZone)
            .FirstOrDefault(block => block.Start.ToUnixTimeSeconds() == start.ToUnixTimeSeconds())
            ?? throw new ApiError(409, "not_vacant", "Este horário não está mais vago.");
    }

    /// <summary>Os turnos da pessoa e, onde ela é cuidadora, os vagos que ainda não acabaram.</summary>
    public static async Task<Agenda> AgendaAsync(
        ZelarDbContext database, Guid userId, DateOnly from, DateOnly to, DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        var memberships = await (
            from membership in database.Memberships
            where membership.UserId == userId && membership.RemovedAt == null
            join patient in database.Patients on membership.PatientId equals patient.Id
            orderby patient.Nickname
            select patient)
            .ToListAsync(cancellationToken);
        var (mine, open) = (new List<ShiftResponse>(), new List<OpenShift>());
        foreach (var entry in memberships)
        {
            var agenda = await PatientAgendaAsync(
                database, userId, entry, from, to, now, cancellationToken);
            mine.AddRange(agenda.Shifts);
            open.AddRange(agenda.Open);
        }

        return new([.. mine.OrderBy(shift => shift.Start)], [.. open.OrderBy(gap => gap.Start)]);
    }

    /// <summary>A parte de um paciente na agenda.</summary>
    public static async Task<Agenda> PatientAgendaAsync(
        ZelarDbContext database, Guid userId, Patient patient, DateOnly from, DateOnly to,
        DateTimeOffset now, CancellationToken cancellationToken)
    {
        var shifts = await database.Shifts
            .Where(shift => shift.PatientId == patient.Id && shift.UserId == userId)
            .Within(Days(from, to, patient.TimeZone))
            .OrderBy(shift => shift.PlannedStart ?? shift.StartedAt)
            .ToListAsync(cancellationToken);
        var responses = await ShiftQueries.ResponsesAsync(database, shifts, now, cancellationToken);
        var gaps = await GapsAsync(database, patient, from, to, now, cancellationToken);
        return new(
            [.. responses.Select(shift => shift with { PatientName = patient.Nickname })],
            [.. gaps.Select(gap => Remaining(gap, now))
                .OfType<TimeRange>()
                .Select(gap => new OpenShift(patient.Id, patient.Nickname, gap.Start, gap.End))]);
    }

    /// <summary>O vago em andamento começa agora; nulo no que acabou ou tem menos de um minuto.</summary>
    private static TimeRange? Remaining(TimeRange gap, DateTimeOffset now)
    {
        if (gap.Start > now)
        {
            return gap;
        }

        var rest = gap with { Start = PatientTime.ToMinute(now) };
        return gap.End > now && rest.End - rest.Start >= TimeSpan.FromMinutes(1) ? rest : null;
    }

    public static async Task<ShiftCaregiver[]> CaregiversAsync(
        ZelarDbContext database, Guid patientId, CancellationToken cancellationToken)
    {
        var members = await (
            from membership in database.Memberships
            where membership.PatientId == patientId && membership.RemovedAt == null
            join user in database.Users on membership.UserId equals user.Id
            orderby user.Name
            select new { user.Id, user.Name })
            .ToListAsync(cancellationToken);
        return [.. members.Select(member => ShiftCaregiver.From(member.Id, member.Name))];
    }

    /// <summary>Os pendentes que a pessoa fez e os que ela decide, como responsável.</summary>
    public static async Task<ShiftRequestResponse[]> PendingRequestsAsync(
        ZelarDbContext database, Guid userId, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var decides = PatientsWhereResponsible(database, userId);
        return await RequestResponsesAsync(
            database,
            database.ShiftRequests.Where(request => request.Status == ShiftRequestStatus.Pending
                && request.ExpiresAt > now && (request.UserId == userId || decides.Contains(request.PatientId))),
            cancellationToken);
    }

    public static IQueryable<Guid> PatientsWhereResponsible(ZelarDbContext database, Guid userId) =>
        database.Memberships
            .Where(member => member.UserId == userId && member.RemovedAt == null
                && member.Roles.Contains(Role.Responsible))
            .Select(member => member.PatientId);

    /// <summary>Todas as séries do paciente, para a exportação dos dados.</summary>
    public static Task<ExportedShiftSeries[]> ExportSeriesAsync(
        ZelarDbContext database, Guid patientId, CancellationToken cancellationToken) =>
        (from series in database.ShiftSeries
         where series.PatientId == patientId
         join caregiver in database.Users on series.CaregiverUserId equals caregiver.Id
         join creator in database.Users on series.CreatedByUserId equals creator.Id
         orderby series.CreatedAt, series.Id
         select new ExportedShiftSeries(
             series.Id, caregiver.Name, series.FirstDate, series.StartTime, series.DurationMinutes, series.Repeat,
             series.Until, series.Note, series.AgreementOnFile, creator.Name, series.CreatedAt))
        .ToArrayAsync(cancellationToken);

    /// <summary>Todos os pedidos, em qualquer situação, para a exportação dos dados.</summary>
    public static Task<ShiftRequestResponse[]> ExportRequestsAsync(
        ZelarDbContext database, Guid patientId, CancellationToken cancellationToken) =>
        RequestResponsesAsync(
            database, database.ShiftRequests.Where(request => request.PatientId == patientId), cancellationToken);

    public static async Task<ShiftRequestResponse> RequestResponseAsync(
        ZelarDbContext database, ShiftRequest request, CancellationToken cancellationToken) =>
        (await RequestResponsesAsync(
            database, database.ShiftRequests.Where(entity => entity.Id == request.Id), cancellationToken))[0];

    private static async Task<ShiftRequestResponse[]> RequestResponsesAsync(
        ZelarDbContext database, IQueryable<ShiftRequest> requests, CancellationToken cancellationToken)
    {
        var rows = await (
            from request in requests
            join user in database.Users on request.UserId equals user.Id
            join patient in database.Patients on request.PatientId equals patient.Id
            orderby request.Start, request.Id
            select new { Request = request, user.Name, patient.Nickname })
            .ToListAsync(cancellationToken);
        return [.. rows.Select(row => new ShiftRequestResponse(
            row.Request.Id, row.Request.PatientId, row.Nickname, row.Request.Status,
            ShiftCaregiver.From(row.Request.UserId, row.Name), row.Request.Start, row.Request.End,
            row.Request.CreatedAt, row.Request.ExpiresAt, row.Request.Note))];
    }

    private static async Task<List<TimeRange>> GapsAsync(
        ZelarDbContext database, Patient patient, DateOnly from, DateOnly to, DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        var shifts = await database.Shifts
            .Where(shift => shift.PatientId == patient.Id)
            .Within(Days(from, to, patient.TimeZone))
            .ToListAsync(cancellationToken);
        var windows = await PatientEndpoints.CoverageAsync(database, patient.Id, cancellationToken);
        return Coverage.Gaps(patient, windows, [.. shifts.Select(shift => shift.PeriodAt(now))], from, to);
    }

    public static TimeRange Days(DateOnly from, DateOnly to, string timeZoneId) => new(
        PatientTime.ToInstant(from, TimeOnly.MinValue, timeZoneId),
        PatientTime.ToInstant(to, TimeOnly.MinValue, timeZoneId));
}
