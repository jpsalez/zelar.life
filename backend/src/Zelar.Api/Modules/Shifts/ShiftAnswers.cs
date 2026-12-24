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
            throw new ApiError(409, "shift_not_pending", "Este turno não está esperando confirmação.");
        }

        shift.ConfirmedAt = now;
        shift.UpdatedAt = now;
        database.AddAudit(patientId, userId, "confirm", nameof(Shift), shift.Id, now);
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
        await Notifier.ShiftDeclinedAsync(database, patientId, shift.Id, cancellationToken);
        await database.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
    }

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
