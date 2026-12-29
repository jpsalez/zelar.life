using Microsoft.EntityFrameworkCore;
using Zelar.Api.Common;
using Zelar.Api.Data;
using Zelar.Api.Jobs;
using Zelar.Api.Modules.Inbox;
using Zelar.Api.Modules.Patients;

namespace Zelar.Api.Modules.Shifts;

/// <summary>As transições por horário. Cada paciente é tratado travado, e rodar duas vezes não repete nada.</summary>
public static class ShiftJobs
{
    /// <returns>Os pacientes em que algo falhou.</returns>
    public static async Task<List<Guid>> RunAsync(
        ZelarDbContext database, List<Guid> patientIds, DateTimeOffset now, ILogger logger,
        CancellationToken cancellationToken)
    {
        return
        [
            .. await CloseOverdueAsync(database, patientIds, now, logger, cancellationToken),
            .. await ExpireRequestsAsync(database, patientIds, now, logger, cancellationToken),
            .. await ExtendSeriesAsync(database, patientIds, now, logger, cancellationToken),
        ];
    }

    /// <summary>Encerra os turnos esquecidos (contrato 5.3).</summary>
    private static Task<List<Guid>> CloseOverdueAsync(
        ZelarDbContext database, List<Guid> patientIds, DateTimeOffset now, ILogger logger,
        CancellationToken cancellationToken)
    {
        var (plannedEndLimit, startLimit) = (now - ShiftRules.AfterPlannedEnd, now - ShiftRules.WithoutPlannedEnd);
        var overdue = database.Shifts.Active().Where(shift => patientIds.Contains(shift.PatientId) && (shift.PlannedEnd != null
            ? shift.PlannedEnd <= plannedEndLimit
            : shift.StartedAt <= startLimit));
        return PatientJobs.ForEachAsync(
            database, overdue.Select(shift => shift.PatientId), logger,
            async patient =>
            {
                // Lidos depois da trava: alguém pode ter encerrado enquanto se esperava por ela.
                foreach (var shift in await overdue.Where(shift => shift.PatientId == patient.Id)
                    .ToListAsync(cancellationToken))
                {
                    await ShiftRules.CloseBySystemAsync(database, shift, endedAt: now, now, cancellationToken);
                    // O próximo da lista precisa ver este já encerrado, para não receber de volta os atrasos.
                    await database.SaveChangesAsync(cancellationToken);
                }
            },
            cancellationToken);
    }

    private static Task<List<Guid>> ExpireRequestsAsync(
        ZelarDbContext database, List<Guid> patientIds, DateTimeOffset now, ILogger logger,
        CancellationToken cancellationToken)
    {
        var due = database.ShiftRequests.Where(
            request => patientIds.Contains(request.PatientId) && request.Status == ShiftRequestStatus.Pending
                && request.ExpiresAt <= now);
        return PatientJobs.ForEachAsync(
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
    private static Task<List<Guid>> ExtendSeriesAsync(
        ZelarDbContext database, List<Guid> patientIds, DateTimeOffset now, ILogger logger,
        CancellationToken cancellationToken)
    {
        var horizon = DateOnly.FromDateTime(now.UtcDateTime).AddDays(SeriesGenerator.HorizonDays);
        var behind = database.ShiftSeries.Where(series => patientIds.Contains(series.PatientId)
            && series.GeneratedThrough < horizon && (series.Until == null || series.GeneratedThrough < series.Until));
        return PatientJobs.ForEachAsync(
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
}
