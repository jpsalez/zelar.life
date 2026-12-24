using Microsoft.EntityFrameworkCore;
using Zelar.Api.Common;
using Zelar.Api.Data;
using Zelar.Api.Modules.Inbox;
using Zelar.Api.Modules.Patients;

namespace Zelar.Api.Modules.Shifts;

/// <summary>As transições por horário. Cada paciente é tratado travado, e rodar duas vezes não repete nada.</summary>
public static class ShiftJobs
{
    public static async Task RunAsync(
        ZelarDbContext database, DateTimeOffset now, ILogger logger, CancellationToken cancellationToken)
    {
        await CloseOverdueAsync(database, now, logger, cancellationToken);
        await ExpireRequestsAsync(database, now, logger, cancellationToken);
        await ExtendSeriesAsync(database, now, logger, cancellationToken);
    }

    /// <summary>Encerra os turnos esquecidos (contrato 5.3).</summary>
    private static Task CloseOverdueAsync(
        ZelarDbContext database, DateTimeOffset now, ILogger logger, CancellationToken cancellationToken)
    {
        var (plannedEndLimit, startLimit) = (now - ShiftRules.AfterPlannedEnd, now - ShiftRules.WithoutPlannedEnd);
        var overdue = database.Shifts.Active().Where(shift => shift.PlannedEnd != null
            ? shift.PlannedEnd <= plannedEndLimit
            : shift.StartedAt <= startLimit);
        return ForEachPatientAsync(
            database, overdue.Select(shift => shift.PatientId), logger,
            async patient =>
            {
                // Lidos depois da trava: alguém pode ter encerrado enquanto se esperava por ela.
                foreach (var shift in await overdue.Where(shift => shift.PatientId == patient.Id)
                    .ToListAsync(cancellationToken))
                {
                    await ShiftRules.CloseBySystemAsync(database, shift, endedAt: now, now, cancellationToken);
                }
            },
            cancellationToken);
    }

    private static Task ExpireRequestsAsync(
        ZelarDbContext database, DateTimeOffset now, ILogger logger, CancellationToken cancellationToken)
    {
        var due = database.ShiftRequests.Where(
            request => request.Status == ShiftRequestStatus.Pending && request.ExpiresAt <= now);
        return ForEachPatientAsync(
            database, due.Select(request => request.PatientId), logger,
            async patient =>
            {
                var requests = await due.Where(request => request.PatientId == patient.Id)
                    .ToListAsync(cancellationToken);
                await Notifier.RequestsClosedAsync(database, requests, now, cancellationToken);
                foreach (var request in requests)
                {
                    request.Status = ShiftRequestStatus.Expired;
                    database.Add(new AuditEntry
                    {
                        PatientId = patient.Id,
                        Via = AuditVia.System,
                        Action = "expire",
                        EntityType = nameof(ShiftRequest),
                        EntityId = request.Id,
                        At = now,
                    });
                }
            },
            cancellationToken);
    }

    /// <summary>Uma vez por dia, cada série ganha o dia que entrou no horizonte.</summary>
    private static Task ExtendSeriesAsync(
        ZelarDbContext database, DateTimeOffset now, ILogger logger, CancellationToken cancellationToken)
    {
        var horizon = DateOnly.FromDateTime(now.UtcDateTime).AddDays(SeriesGenerator.HorizonDays);
        var behind = database.ShiftSeries.Where(series =>
            series.GeneratedThrough < horizon && (series.Until == null || series.GeneratedThrough < series.Until));
        return ForEachPatientAsync(
            database, behind.Select(series => series.PatientId), logger,
            async patient =>
            {
                foreach (var series in await behind.Where(series => series.PatientId == patient.Id)
                    .ToListAsync(cancellationToken))
                {
                    await SeriesGenerator.GenerateAsync(database, series, patient, now, cancellationToken);
                }
            },
            cancellationToken);
    }

    /// <summary>A falha em um paciente não impede os demais.</summary>
    private static async Task ForEachPatientAsync(
        ZelarDbContext database, IQueryable<Guid> patientIds, ILogger logger, Func<Patient, Task> action,
        CancellationToken cancellationToken)
    {
        foreach (var patientId in await patientIds.Distinct().ToListAsync(cancellationToken))
        {
            try
            {
                await using var transaction = await database.Database.BeginTransactionAsync(cancellationToken);
                await action(await PatientEndpoints.LockPatientAsync(database, patientId, cancellationToken));
                await database.SaveChangesAsync(cancellationToken);
                await transaction.CommitAsync(cancellationToken);
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                logger.LogError("Falha nas tarefas de turno do paciente {PatientId}", patientId);
                database.ChangeTracker.Clear();
            }
        }
    }
}
