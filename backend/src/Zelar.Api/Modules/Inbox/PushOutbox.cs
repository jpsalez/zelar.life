using Microsoft.EntityFrameworkCore;
using Zelar.Api.Common;
using Zelar.Api.Data;

namespace Zelar.Api.Modules.Inbox;

/// <summary>
/// Manda a fila de push fora de qualquer transação. Cada envio é reservado por um prazo antes de sair: outra
/// instância não o pega, e uma queda no meio só o atrasa.
/// </summary>
public static class PushOutbox
{
    private const int BatchSize = 20;
    private const int MaxAttempts = 5;
    // Com 10 s entre elas, o alarme atravessa uns 5 minutos de provedor fora.
    private const int MaxUrgentAttempts = 30;
    private static readonly TimeSpan Lease = TimeSpan.FromMinutes(2);
    private static readonly TimeSpan FirstRetry = TimeSpan.FromSeconds(30);
    private static readonly TimeSpan EmergencyRetry = TimeSpan.FromSeconds(10);
    private static readonly TimeSpan Retention = TimeSpan.FromDays(30);

    private record Outgoing(Delivery Delivery, PushMessage Message, bool Urgent);

    public static async Task SendDueAsync(
        ZelarDbContext database, IPushSender sender, TimeProvider clock, ILogger logger,
        CancellationToken cancellationToken)
    {
        while (await ClaimAsync(database, clock.GetUtcNow(), cancellationToken) is { Count: > 0 } claimed)
        {
            var sendable = await SendableAsync(database, claimed, cancellationToken);
            await CancelAsync(
                database, [.. claimed.Except(sendable.Select(outgoing => outgoing.Delivery.Id))], cancellationToken);
            foreach (var outgoing in sendable)
            {
                await SendAsync(database, sender, outgoing, clock, logger, cancellationToken);
            }
        }
    }

    /// <summary>Apaga o que já saiu da fila há tempo.</summary>
    public static Task PurgeAsync(
        ZelarDbContext database, DateTimeOffset now, CancellationToken cancellationToken) =>
        database.Deliveries
            .Where(delivery => delivery.Status != DeliveryStatus.Queued && delivery.NextAttemptAt < now - Retention)
            .ExecuteDeleteAsync(cancellationToken);

    /// <summary>Emergência primeiro.</summary>
    private static Task<List<Guid>> ClaimAsync(
        ZelarDbContext database, DateTimeOffset now, CancellationToken cancellationToken) =>
        database.Database.SqlQuery<Guid>($"""
            UPDATE "Deliveries" SET "NextAttemptAt" = {now + Lease}, "Attempts" = "Attempts" + 1
            WHERE "Id" IN (
                SELECT delivery."Id" FROM "Deliveries" AS delivery
                JOIN "InboxItems" AS item ON item."Id" = delivery."InboxItemId"
                WHERE delivery."Channel" = 'Push' AND delivery."Status" = 'Queued' AND delivery."NextAttemptAt" <= {now}
                ORDER BY item."Kind" = 'Emergency' DESC, delivery."NextAttemptAt"
                LIMIT {BatchSize}
                FOR UPDATE OF delivery SKIP LOCKED)
            RETURNING "Id" AS "Value"
            """).ToListAsync(cancellationToken);

    /// <summary>
    /// Confere de novo na hora de enviar: aviso ainda de pé, aparelho ainda da pessoa e acesso ao paciente.
    /// </summary>
    private static async Task<List<Outgoing>> SendableAsync(
        ZelarDbContext database, List<Guid> claimed, CancellationToken cancellationToken)
    {
        var rows = await (
            from delivery in database.Deliveries.AsNoTracking()
            where claimed.Contains(delivery.Id)
            join item in database.InboxItems on delivery.InboxItemId equals item.Id
            join device in database.Devices on delivery.DeviceId equals device.Id
            join patient in database.Patients on item.PatientId equals patient.Id
            where device.RevokedAt == null && device.UserId == item.RecipientUserId
                && (item.ResolvedAt == null || delivery.Signal != PushSignal.Notice)
                && database.Memberships.Any(member => member.PatientId == item.PatientId
                    && member.UserId == item.RecipientUserId && member.RemovedAt == null)
            orderby item.Kind == InboxKind.Emergency descending, item.CreatedAt
            // Alarme já calado não volta a tocar numa nova tentativa.
            let silenced = database.Deliveries.Any(
                other => other.InboxItemId == item.Id && other.Signal == PushSignal.StopAlarm)
            select new { delivery, item, device.PushToken, patient.Nickname, silenced })
            .ToListAsync(cancellationToken);
        return
        [
            .. rows.Select(row => new Outgoing(
                row.delivery,
                Message(row.delivery.Signal, row.item, row.PushToken, row.Nickname, row.silenced),
                row.item.Kind == InboxKind.Emergency)),
        ];
    }

    private static PushMessage Message(
        PushSignal signal, InboxItem item, string token, string nickname, bool silenced)
    {
        var title = signal switch
        {
            PushSignal.StopAlarm => null,
            PushSignal.EmergencyClosed => PushText.Of(item.Kind, pending: false, nickname),
            _ => PushText.Of(item.Kind, item.Pending, nickname),
        };
        var alarm = signal == PushSignal.Notice && item.Kind == InboxKind.Emergency && item.Pending && !silenced;
        return new(token, signal, title, alarm, item.Id, item.PatientId, item.Link, item.DedupKey);
    }

    private static async Task SendAsync(
        ZelarDbContext database, IPushSender sender, Outgoing outgoing, TimeProvider clock, ILogger logger,
        CancellationToken cancellationToken)
    {
        var delivery = outgoing.Delivery;
        try
        {
            var result = await sender.SendAsync(outgoing.Message, cancellationToken);
            var now = clock.GetUtcNow();
            if (result == PushResult.InvalidToken)
            {
                await database.Devices.Where(device => device.Id == delivery.DeviceId)
                    .ExecuteUpdateAsync(set => set.SetProperty(device => device.RevokedAt, now), cancellationToken);
                await FinishAsync(
                    database, delivery.Id, DeliveryStatus.Failed, null, "invalid_token", cancellationToken);
                return;
            }

            await FinishAsync(database, delivery.Id, DeliveryStatus.Sent, now, null, cancellationToken);
        }
        catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
        {
            // Só o tipo: a mensagem do provedor pode trazer o token ou o texto.
            var error = exception.GetType().Name;
            logger.LogWarning("Falha no envio {DeliveryId}: {Error}", delivery.Id, error);
            await RetryAsync(database, outgoing, clock.GetUtcNow(), error, cancellationToken);
        }
    }

    private static Task RetryAsync(
        ZelarDbContext database, Outgoing outgoing, DateTimeOffset now, string error,
        CancellationToken cancellationToken)
    {
        var delivery = outgoing.Delivery;
        if (delivery.Attempts >= (outgoing.Urgent ? MaxUrgentAttempts : MaxAttempts))
        {
            return FinishAsync(database, delivery.Id, DeliveryStatus.Failed, null, error, cancellationToken);
        }

        var wait = outgoing.Urgent ? EmergencyRetry : FirstRetry * Math.Pow(4, delivery.Attempts - 1);
        return Queued(database, [delivery.Id]).ExecuteUpdateAsync(
            set => set.SetProperty(entity => entity.NextAttemptAt, now + wait)
                .SetProperty(entity => entity.Error, error),
            cancellationToken);
    }

    private static Task CancelAsync(
        ZelarDbContext database, List<Guid> ids, CancellationToken cancellationToken) =>
        Queued(database, ids).ExecuteUpdateAsync(
            set => set.SetProperty(delivery => delivery.Status, DeliveryStatus.Canceled), cancellationToken);

    private static Task FinishAsync(
        ZelarDbContext database, Guid id, DeliveryStatus status, DateTimeOffset? sentAt, string? error,
        CancellationToken cancellationToken) =>
        Queued(database, [id]).ExecuteUpdateAsync(
            set => set.SetProperty(delivery => delivery.Status, status)
                .SetProperty(delivery => delivery.SentAt, sentAt)
                .SetProperty(delivery => delivery.Error, error),
            cancellationToken);

    // O que foi cancelado enquanto saía continua cancelado.
    private static IQueryable<Delivery> Queued(ZelarDbContext database, List<Guid> ids) =>
        database.Deliveries.Where(delivery => ids.Contains(delivery.Id) && delivery.Status == DeliveryStatus.Queued);
}
