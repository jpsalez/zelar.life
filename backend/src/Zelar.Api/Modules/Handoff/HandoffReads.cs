using Microsoft.EntityFrameworkCore;
using Zelar.Api.Common;
using Zelar.Api.Data;
using Zelar.Api.Modules.Inbox;
using Zelar.Api.Modules.Plan;
using Zelar.Api.Modules.Records;
using Zelar.Api.Modules.Shifts;
using Zelar.Api.Modules.Team;

namespace Zelar.Api.Modules.Handoff;

/// <summary>"Li e assumo": não é condição para nada (contrato 5.10).</summary>
public static class HandoffReads
{
    /// <returns>Falso se a pessoa já tinha lido.</returns>
    public static async Task<bool> ConfirmAsync(
        ZelarDbContext database, Guid userId, Guid patientId, Guid handoffId, DateTimeOffset readAt,
        bool fromOutbox, DateTimeOffset now, CancellationToken cancellationToken)
    {
        // Com o relógio do aparelho adiantado, a leitura é aceita como de agora (contrato 10.3).
        readAt = RecordRules.NotAhead(readAt.ToUniversalTime(), now);
        if (!RecordRules.IsSupported(readAt.Year))
        {
            throw RecordRules.Invalid();
        }

        await using var transaction = await database.Database.BeginTransactionAsync(cancellationToken);
        var (_, roles, _) = await PatientAccess.LockToRecordAsync(
            database, userId, patientId, fromOutbox ? readAt : null, cancellationToken);
        var handoff = await FindReceivedAsync(database, userId, patientId, handoffId, readAt, cancellationToken);
        if (await database.HandoffAcks.AnyAsync(
            ack => ack.HandoffId == handoffId && ack.UserId == userId, cancellationToken))
        {
            return false;
        }

        // O recado que o fim real trouxe depois do automático não foi visto por quem leu antes dele.
        var isOutdated = handoff is { ClosedBySystem: true, ClosedByUserId: not null } && readAt < handoff.ReceivedAt;
        if (!isOutdated)
        {
            database.Add(
                new HandoffAck { HandoffId = handoffId, UserId = userId, ReadAt = readAt, ReceivedAt = now });
        }

        if (roles.Contains(Role.Caregiver))
        {
            await MarkShownChangesAsync(database, userId, handoff, readAt, cancellationToken);
        }

        await database.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return !isOutdated;
    }

    /// <summary>
    /// Só se lê a passagem que o turno de <paramref name="readAt"/> recebeu, senão a leitura daria acesso a qualquer
    /// uma: a última enviada até o início dele que já tinha chegado ao servidor, ou uma enviada durante ele.
    /// </summary>
    private static async Task<Handoff> FindReceivedAsync(
        ZelarDbContext database, Guid userId, Guid patientId, Guid handoffId, DateTimeOffset readAt,
        CancellationToken cancellationToken)
    {
        var handoff = await database.Handoffs.AsNoTracking().SingleOrDefaultAsync(
            handoff => handoff.Id == handoffId && handoff.PatientId == patientId, cancellationToken)
            ?? throw ApiError.NotFound();
        var shift = await ShiftRules.CoveringAsync(database, userId, patientId, readAt, cancellationToken)
            ?? throw new ApiError(409, "shift_not_active", "Inicie um turno para assumir a passagem.");
        var wasReceived = handoff.SentAt > shift.StartedAt
            ? shift.EndedAt is null || handoff.SentAt <= shift.EndedAt
            : !await database.Handoffs.AnyAsync(
                newer => newer.PatientId == patientId && newer.SentAt > handoff.SentAt
                    && newer.SentAt <= shift.StartedAt && newer.ReceivedAt <= readAt,
                cancellationToken);
        return wasReceived ? handoff : throw ApiError.NotFound();
    }

    private static async Task MarkShownChangesAsync(
        ZelarDbContext database, Guid userId, Handoff handoff, DateTimeOffset readAt,
        CancellationToken cancellationToken)
    {
        var changes = await PlanChanges.ForReaderAsync(
            database, userId, handoff.PatientId, readAt, cancellationToken);
        var shown = changes.Since(handoff.ShiftStart, until: readAt)
            .Where(change => change is { Medication: true, SeenAt: null })
            .Select(change => change.Id)
            .ToList();
        await Notifier.ChangesSeenAsync(database, userId, shown, readAt, cancellationToken);
        database.AddRange(shown.Select(versionId => new PlanChangeSeen
        {
            PlanItemVersionId = versionId,
            UserId = userId,
            SeenAt = readAt,
        }));
    }
}
