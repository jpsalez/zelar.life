using Microsoft.EntityFrameworkCore;
using Zelar.Api.Data;
using Zelar.Api.Modules.Inbox;
using Zelar.Api.Modules.Shifts;

namespace Zelar.Api.Jobs;

/// <summary>
/// As tarefas por horário, só dos pacientes cuja hora chegou. Instâncias em paralelo pegam pacientes diferentes.
/// </summary>
public static class PatientSchedule
{
    private const int BatchSize = 100;

    /// <summary>
    /// Até quando o paciente pego fica reservado. Também é a nova tentativa, se algo falhar, e a releitura de quem
    /// teve avisos gravados.
    /// </summary>
    private static readonly TimeSpan Lease = TimeSpan.FromMinutes(1);

    /// <returns>Se pode haver mais vencidos, além deste lote.</returns>
    public static async Task<bool> RunDueAsync(
        ZelarDbContext database, DateTimeOffset now, ILogger logger, CancellationToken cancellationToken)
    {
        database.ChangeTracker.Clear();
        // Sem as frações que o banco não guarda: a reserva precisa voltar igual na comparação.
        var lease = DateTimeOffset.FromUnixTimeMilliseconds((now + Lease).ToUnixTimeMilliseconds());
        var patientIds = await ClaimAsync(database, now, lease, cancellationToken);
        if (patientIds.Count == 0)
        {
            return false;
        }

        var failed = await ShiftJobs.RunAsync(database, patientIds, now, logger, cancellationToken);
        // Depois das transições de turno, para avisar já sobre o que elas deixaram.
        var settled = await TimedNoticeJobs.RunAsync(database, patientIds, now, logger, cancellationToken);
        await SaveNextAsync(
            database, settled.Where(facts => !failed.Contains(facts.State.Patient.Id)), now, lease,
            cancellationToken);
        return patientIds.Count == BatchSize;
    }

    public static Task<DateTimeOffset?> NextAsync(ZelarDbContext database, CancellationToken cancellationToken) =>
        database.PatientChecks.MinAsync(check => (DateTimeOffset?)check.DueAt, cancellationToken);

    private static Task<List<Guid>> ClaimAsync(
        ZelarDbContext database, DateTimeOffset now, DateTimeOffset lease, CancellationToken cancellationToken) =>
        database.Database.SqlQuery<Guid>($"""
            UPDATE "PatientChecks" SET "DueAt" = {lease}
            WHERE "PatientId" IN (
                SELECT "PatientId" FROM "PatientChecks" WHERE "DueAt" <= {now}
                ORDER BY "DueAt" LIMIT {BatchSize} FOR UPDATE SKIP LOCKED)
            RETURNING "PatientId"
            """).ToListAsync(cancellationToken);

    /// <summary>Quem mudou durante a rodada já não tem a reserva, e a hora dele continua sendo já.</summary>
    private static async Task SaveNextAsync(
        ZelarDbContext database, IEnumerable<TimedFacts> settled, DateTimeOffset now, DateTimeOffset lease,
        CancellationToken cancellationToken)
    {
        var next = settled.ToDictionary(facts => facts.State.Patient.Id, NextCheck.Of);
        var ids = next.Keys.ToList();
        var requests = await database.ShiftRequests
            .Where(request => ids.Contains(request.PatientId) && request.Status == ShiftRequestStatus.Pending
                && request.ExpiresAt > now)
            .GroupBy(request => request.PatientId)
            .Select(group => new { PatientId = group.Key, ExpiresAt = group.Min(request => request.ExpiresAt) })
            .ToListAsync(cancellationToken);
        foreach (var request in requests.Where(request => request.ExpiresAt < next[request.PatientId]))
        {
            next[request.PatientId] = request.ExpiresAt;
        }

        Guid[] patientIds = [.. next.Keys];
        DateTimeOffset[] dueAt = [.. next.Values];
        await database.Database.ExecuteSqlAsync($"""
            UPDATE "PatientChecks" AS checks SET "DueAt" = next."DueAt"
            FROM unnest({patientIds}, {dueAt}) AS next("PatientId", "DueAt")
            WHERE checks."PatientId" = next."PatientId" AND checks."DueAt" = {lease}
            """, cancellationToken);
    }
}
