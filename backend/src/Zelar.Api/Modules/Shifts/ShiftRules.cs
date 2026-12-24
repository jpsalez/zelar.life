using Microsoft.EntityFrameworkCore;
using Zelar.Api.Common;
using Zelar.Api.Data;
using Zelar.Api.Modules.Handoff;
using Zelar.Api.Modules.Patients;

namespace Zelar.Api.Modules.Shifts;

public static class ShiftRules
{
    private static readonly TimeSpan AfterPlannedEnd = TimeSpan.FromHours(2);
    private static readonly TimeSpan WithoutPlannedEnd = TimeSpan.FromHours(12);

    public static Task<bool> IsOnShiftAsync(
        ZelarDbContext database, Guid userId, Guid patientId, DateTimeOffset at,
        CancellationToken cancellationToken) =>
        database.Shifts.AnyAsync(
            shift => shift.UserId == userId && shift.PatientId == patientId && shift.StartedAt <= at
                && (shift.EndedAt == null || at <= shift.EndedAt),
            cancellationToken);

    /// <summary>Encerra os turnos esquecidos (contrato 5.3). A falha em um paciente não impede os demais.</summary>
    public static async Task CloseOverdueAsync(
        ZelarDbContext database, DateTimeOffset now, ILogger logger, CancellationToken cancellationToken)
    {
        var patientIds = await Overdue(database, now)
            .Select(shift => shift.PatientId)
            .Distinct()
            .ToListAsync(cancellationToken);
        foreach (var patientId in patientIds)
        {
            try
            {
                await ClosePatientOverdueAsync(database, patientId, now, cancellationToken);
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                logger.LogError("Falha ao encerrar turnos do paciente {PatientId}", patientId);
                database.ChangeTracker.Clear();
            }
        }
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
    /// O fim de um turno encerrado pelo sistema: nunca depois do limite do esquecido nem antes do início.
    /// </summary>
    public static DateTimeOffset WithinLimit(Shift shift, DateTimeOffset endedAt)
    {
        var startedAt = shift.StartedAt!.Value;
        var limit = shift.PlannedEnd + AfterPlannedEnd ?? startedAt + WithoutPlannedEnd;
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
        await HandoffRules.CloseAsync(database, shift, cancellationToken);
    }

    private static async Task ClosePatientOverdueAsync(
        ZelarDbContext database, Guid patientId, DateTimeOffset now, CancellationToken cancellationToken)
    {
        await using var transaction = await database.Database.BeginTransactionAsync(cancellationToken);
        await PatientEndpoints.LockPatientAsync(database, patientId, cancellationToken);
        // Lidos depois da trava: alguém pode ter encerrado enquanto se esperava por ela.
        var shifts = await Overdue(database, now)
            .Where(shift => shift.PatientId == patientId)
            .ToListAsync(cancellationToken);
        foreach (var shift in shifts)
        {
            await CloseBySystemAsync(database, shift, endedAt: now, now, cancellationToken);
        }

        await database.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
    }

    private static IQueryable<Shift> Overdue(ZelarDbContext database, DateTimeOffset now)
    {
        var (plannedEndLimit, startLimit) = (now - AfterPlannedEnd, now - WithoutPlannedEnd);
        return database.Shifts.Active().Where(shift => shift.PlannedEnd != null
            ? shift.PlannedEnd <= plannedEndLimit
            : shift.StartedAt <= startLimit);
    }
}
