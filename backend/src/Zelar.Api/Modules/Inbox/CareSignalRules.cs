using Microsoft.EntityFrameworkCore;
using Zelar.Api.Common;
using Zelar.Api.Data;

namespace Zelar.Api.Modules.Inbox;

public static class CareSignalRules
{
    /// <summary>"É importante" ou "Dispensar": vale a primeira decisão.</summary>
    public static async Task DecideAsync(
        ZelarDbContext database, Guid userId, Guid patientId, Guid signalId, CareSignalDecision decision,
        DateTimeOffset now, CancellationToken cancellationToken)
    {
        await using var transaction = await database.Database.BeginTransactionAsync(cancellationToken);
        await PatientAccess.LockAsync(database, userId, patientId, Permission.Edit, cancellationToken);
        var signal = await database.CareSignals.SingleOrDefaultAsync(
            entity => entity.Id == signalId && entity.PatientId == patientId, cancellationToken)
            ?? throw ApiError.NotFound();
        if (signal.Decision is not null)
        {
            return;
        }

        signal.Decision = decision;
        signal.DecidedByUserId = userId;
        signal.DecidedAt = now;
        database.AddAudit(patientId, userId, "decide", nameof(CareSignal), signal.Id, now, after: new { decision });
        await Notifier.ResolveAsync(
            database, SubjectTypes.CareSignal, [signal.Id.ToString()], now, cancellationToken);
        await database.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
    }
}
