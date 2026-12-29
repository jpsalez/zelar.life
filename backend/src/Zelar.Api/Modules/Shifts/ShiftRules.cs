using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Zelar.Api.Common;
using Zelar.Api.Data;
using Zelar.Api.Modules.Handoff;
using Zelar.Api.Modules.Inbox;
using Zelar.Api.Modules.Patients;

namespace Zelar.Api.Modules.Shifts;

public static class ShiftRules
{
    public static readonly TimeSpan AfterPlannedEnd = TimeSpan.FromHours(2);
    public static readonly TimeSpan WithoutPlannedEnd = TimeSpan.FromHours(12);
    private static readonly CultureInfo Portuguese = CultureInfo.GetCultureInfo("pt-BR");

    public static Task<bool> IsOnShiftAsync(
        ZelarDbContext database, Guid userId, Guid patientId, DateTimeOffset at,
        CancellationToken cancellationToken) =>
        Covering(database, userId, patientId, at).AnyAsync(cancellationToken);

    /// <summary>O turno em que a pessoa estava num instante.</summary>
    public static Task<Shift?> CoveringAsync(
        ZelarDbContext database, Guid userId, Guid patientId, DateTimeOffset at,
        CancellationToken cancellationToken) =>
        Covering(database, userId, patientId, at).AsNoTracking()
            .OrderByDescending(shift => shift.StartedAt)
            .FirstOrDefaultAsync(cancellationToken);

    /// <summary>Compara por minuto: a tela grava a hora sem segundos.</summary>
    private static IQueryable<Shift> Covering(
        ZelarDbContext database, Guid userId, Guid patientId, DateTimeOffset at)
    {
        var minute = PatientTime.ToMinute(at);
        var nextMinute = minute.AddMinutes(1);
        return database.Shifts.Where(shift => shift.UserId == userId && shift.PatientId == patientId
            && shift.StartedAt < nextMinute && (shift.EndedAt == null || shift.EndedAt >= minute));
    }

    /// <summary>Chamado com o paciente travado, quando a pessoa perde o acesso; quem chama grava.</summary>
    public static async Task CloseOnRemovalAsync(
        ZelarDbContext database, Guid patientId, Guid userId, DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        var shift = await database.Shifts.Active().SingleOrDefaultAsync(
            entity => entity.PatientId == patientId && entity.UserId == userId, cancellationToken);
        if (shift is not null)
        {
            await CloseBySystemAsync(database, shift, endedAt: now, now, cancellationToken);
        }
    }

    /// <summary>
    /// Para quem deixa de ser cuidador ou perde o acesso: cancela o que ainda não começou, corta as séries e os
    /// pedidos (contrato 1.7). Chamado com o paciente travado; quem chama grava.
    /// </summary>
    /// <returns>Os turnos que ficaram sem ninguém.</returns>
    public static async Task<VacatedShift[]> RemoveCaregiverAsync(
        ZelarDbContext database, Patient patient, Guid userId, Guid actorId, DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        var shifts = await database.Shifts
            .Where(shift => shift.PatientId == patient.Id && shift.UserId == userId && shift.CanceledAt == null
                && shift.StartedAt == null && shift.PlannedEnd > now)
            .OrderBy(shift => shift.PlannedStart)
            .ToListAsync(cancellationToken);
        shifts.ForEach(shift => Cancel(database, shift, CancelReason.MemberLeft, actorId, now));
        await Notifier.ShiftsSettledAsync(database, shifts, now, cancellationToken);

        var today = PatientTime.ToDate(now, patient.TimeZone);
        var series = await database.ShiftSeries
            .Where(entity => entity.PatientId == patient.Id && entity.CaregiverUserId == userId)
            .ToListAsync(cancellationToken);
        series.ForEach(entity => entity.CutBefore(today));

        var requests = await database.ShiftRequests
            .Where(request => request.PatientId == patient.Id && request.UserId == userId
                && request.Status == ShiftRequestStatus.Pending)
            .ToListAsync(cancellationToken);
        await Notifier.RequestsClosedAsync(database, requests, now, cancellationToken);
        foreach (var request in requests)
        {
            request.Status = ShiftRequestStatus.Canceled;
            database.AddAudit(patient.Id, actorId, "cancel", nameof(ShiftRequest), request.Id, now);
        }

        return
        [
            .. shifts.Select(shift => new VacatedShift(
                shift.Id, Label(new(shift.PlannedStart!.Value, shift.PlannedEnd!.Value), patient.TimeZone))),
        ];
    }

    public static void Cancel(
        ZelarDbContext database, Shift shift, CancelReason reason, Guid actorId, DateTimeOffset now)
    {
        if (shift.CanceledAt is not null)
        {
            return;
        }

        shift.CanceledAt = now;
        shift.CancelReason = reason;
        shift.UpdatedAt = now;
        database.AddAudit(
            shift.PatientId, actorId, "cancel", nameof(Shift), shift.Id, now, after: new { shift.CancelReason });
    }

    /// <summary>Como "sáb 20 dez, 08:00–14:00", no fuso do paciente.</summary>
    public static string Label(TimeRange period, string timeZoneId)
    {
        var zone = TimeZoneInfo.FindSystemTimeZoneById(timeZoneId);
        var start = TimeZoneInfo.ConvertTime(period.Start, zone);
        var end = TimeZoneInfo.ConvertTime(period.End, zone);
        var day = start.ToString("ddd d MMM", Portuguese).Replace(".", "");
        return string.Create(Portuguese, $"{day}, {start:HH:mm}–{end:HH:mm}");
    }

    /// <summary>Quando o turno aberto passa a contar como esquecido (contrato 5.3).</summary>
    public static DateTimeOffset ForgottenAt(Shift shift, DateTimeOffset startedAt) =>
        shift.PlannedEnd + AfterPlannedEnd ?? startedAt + WithoutPlannedEnd;

    /// <summary>
    /// O fim de um turno encerrado pelo sistema: nunca depois do limite do esquecido nem antes do início.
    /// </summary>
    public static DateTimeOffset WithinLimit(Shift shift, DateTimeOffset endedAt)
    {
        var startedAt = shift.StartedAt!.Value;
        var limit = ForgottenAt(shift, startedAt);
        var capped = endedAt < limit ? endedAt : limit;
        return capped > startedAt ? capped : startedAt;
    }

    public static async Task CloseBySystemAsync(
        ZelarDbContext database, Shift shift, DateTimeOffset endedAt, DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        shift.EndedAt = WithinLimit(shift, endedAt);
        shift.AutoClosed = true;
        shift.UpdatedAt = now;
        database.Add(new AuditEntry
        {
            PatientId = shift.PatientId,
            Via = AuditVia.System,
            Action = "end",
            EntityType = nameof(Shift),
            EntityId = shift.Id,
            At = now,
        });
        await HandoffRules.CloseBySystemAsync(database, shift, now, cancellationToken);
        await Notifier.ShiftLeftAsync(database, shift, now, cancellationToken);
    }
}
