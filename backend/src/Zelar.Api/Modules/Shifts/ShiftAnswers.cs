using Microsoft.EntityFrameworkCore;
using Zelar.Api.Common;
using Zelar.Api.Data;
using Zelar.Api.Modules.Inbox;
using Zelar.Api.Modules.Records;

namespace Zelar.Api.Modules.Shifts;

/// <summary>"Confirmar" e "Não posso", de quem foi escalado.</summary>
public static class ShiftAnswers
{
    public static async Task<Shift> ConfirmAsync(
        ZelarDbContext database, Guid userId, Guid patientId, Guid shiftId, DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        await using var transaction = await database.Database.BeginTransactionAsync(cancellationToken);
        var shift = await LockOwnAsync(database, userId, patientId, shiftId, cancellationToken);
        if (shift.CanceledAt is null && shift.ConfirmedAt is not null)
        {
            return shift;
        }

        if (shift.CanceledAt is not null || ScheduleRules.IsLocked(shift, now))
        {
            throw NotPending();
        }

        Confirm(database, shift, userId, now);
        await Notifier.ShiftsSettledAsync(database, [shift], now, cancellationToken);
        await database.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return shift;
    }

    public static async Task DeclineAsync(
        ZelarDbContext database, Guid userId, Guid patientId, Guid shiftId, Scope scope, string? note,
        DateTimeOffset now, CancellationToken cancellationToken)
    {
        RecordRules.CheckLength(note);
        await using var transaction = await database.Database.BeginTransactionAsync(cancellationToken);
        var shift = await LockOwnAsync(database, userId, patientId, shiftId, cancellationToken);
        if (shift.CancelReason == CancelReason.Declined)
        {
            return;
        }

        if (shift.CanceledAt is not null || ScheduleRules.IsLocked(shift, now))
        {
            throw ScheduleRules.Locked();
        }

        await ScheduleWriter.CutAsync(
            database, shift, scope, CancelReason.Declined, userId, now, cancellationToken);
        database.AddAudit(patientId, userId, "decline", nameof(Shift), shift.Id, now, after: new { note });
        await Notifier.ShiftDeclinedAsync(database, [shift], now, cancellationToken);
        await database.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
    }

    /// <summary>Confirma todos os plantões da série que ainda esperam resposta.</summary>
    public static async Task ConfirmSeriesAsync(
        ZelarDbContext database, Guid userId, Guid patientId, Guid seriesId, DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        await using var transaction = await database.Database.BeginTransactionAsync(cancellationToken);
        var (_, shifts) = await LockOwnSeriesAsync(database, userId, patientId, seriesId, now, cancellationToken);
        shifts.ForEach(shift => Confirm(database, shift, userId, now));
        await Notifier.ShiftsSettledAsync(database, shifts, now, cancellationToken);
        await database.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
    }

    /// <summary>"Não posso" para o que ainda espera resposta; a série deixa de ganhar dias.</summary>
    public static async Task DeclineSeriesAsync(
        ZelarDbContext database, Guid userId, Guid patientId, Guid seriesId, string? note, DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        RecordRules.CheckLength(note);
        await using var transaction = await database.Database.BeginTransactionAsync(cancellationToken);
        var (series, shifts) = await LockOwnSeriesAsync(
            database, userId, patientId, seriesId, now, cancellationToken);
        series.CutBefore(shifts[0].LocalDate);
        foreach (var shift in shifts)
        {
            ShiftRules.Cancel(database, shift, CancelReason.Declined, userId, now);
        }

        database.AddAudit(patientId, userId, "decline", nameof(ShiftSeries), series.Id, now, after: new { note });
        await Notifier.ShiftsSettledAsync(database, shifts, now, cancellationToken);
        await Notifier.ShiftDeclinedAsync(database, shifts, now, cancellationToken, endsSeries: true);
        await database.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
    }

    /// <summary>Os plantões futuros da série ainda sem resposta, contando o que a transação já mudou.</summary>
    public static async Task<List<Shift>> UnansweredAsync(
        ZelarDbContext database, Guid seriesId, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var open = await database.Shifts
            .Where(shift => shift.SeriesId == seriesId && shift.StartedAt == null && shift.PlannedEnd > now)
            .OrderBy(shift => shift.PlannedStart)
            .ToListAsync(cancellationToken);
        return [.. open.Where(shift => shift.CanceledAt is null && shift.ConfirmedAt is null)];
    }

    private static void Confirm(ZelarDbContext database, Shift shift, Guid userId, DateTimeOffset now)
    {
        shift.ConfirmedAt = now;
        shift.UpdatedAt = now;
        database.AddAudit(shift.PatientId, userId, "confirm", nameof(Shift), shift.Id, now);
    }

    private static async Task<(ShiftSeries Series, List<Shift> Unanswered)> LockOwnSeriesAsync(
        ZelarDbContext database, Guid userId, Guid patientId, Guid seriesId, DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        await PatientAccess.LockAsync(database, userId, patientId, Permission.View, cancellationToken);
        var series = await database.ShiftSeries.SingleOrDefaultAsync(
            entity => entity.Id == seriesId && entity.PatientId == patientId, cancellationToken)
            ?? throw ApiError.NotFound();
        if (series.CaregiverUserId != userId)
        {
            throw new ApiError(403, "forbidden", "Só quem foi escalado responde por este turno.");
        }

        var unanswered = await UnansweredAsync(database, seriesId, now, cancellationToken);
        return unanswered.Count > 0 ? (series, unanswered) : throw NotPending();
    }

    private static ApiError NotPending() =>
        new(409, "shift_not_pending", "Este turno não está esperando confirmação.");

    private static async Task<Shift> LockOwnAsync(
        ZelarDbContext database, Guid userId, Guid patientId, Guid shiftId, CancellationToken cancellationToken)
    {
        await PatientAccess.LockAsync(database, userId, patientId, Permission.View, cancellationToken);
        var shift = await ScheduleWriter.FindAsync(database, patientId, shiftId, cancellationToken);
        return shift.UserId == userId
            ? shift
            : throw new ApiError(403, "forbidden", "Só quem foi escalado responde por este turno.");
    }
}
