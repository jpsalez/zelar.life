using Microsoft.EntityFrameworkCore;
using Zelar.Api.Common;
using Zelar.Api.Data;

namespace Zelar.Api.Modules.Inbox;

/// <summary>Os envios de push da fila.</summary>
public static class PushOutbox
{
    // Cada envio pode levar 10 s: mais que isto passaria da reserva, e outra instância os repetiria.
    private const int BatchSize = 10;
    private const int MaxAttempts = 5;
    // Com 10 s entre elas, o alarme atravessa uns 5 minutos de provedor fora.
    private const int MaxUrgentAttempts = 30;
    private static readonly TimeSpan FirstRetry = TimeSpan.FromSeconds(30);
    private static readonly TimeSpan EmergencyRetry = TimeSpan.FromSeconds(10);

    private record Outgoing(Delivery Delivery, PushMessage Message, bool Urgent);

    public static async Task SendDueAsync(
        ZelarDbContext database, IPushSender sender, TimeProvider clock, ILogger logger,
        CancellationToken cancellationToken)
    {
        while (await DeliveryQueue.ClaimAsync(
            database, DeliveryChannel.Push, BatchSize, clock.GetUtcNow(), cancellationToken)
            is { Count: > 0 } claimed)
        {
            var sendable = await SendableAsync(database, claimed, cancellationToken);
            await DeliveryQueue.CancelAsync(
                database, [.. claimed.Except(sendable.Select(outgoing => outgoing.Delivery.Id))], cancellationToken);
            foreach (var outgoing in sendable)
            {
                var delivery = outgoing.Delivery;
                await DeliveryQueue.AttemptAsync(
                    database, delivery,
                    () => SendAsync(database, sender, outgoing, clock, cancellationToken),
                    outgoing.Urgent ? MaxUrgentAttempts : MaxAttempts,
                    outgoing.Urgent ? EmergencyRetry : FirstRetry * Math.Pow(4, delivery.Attempts - 1),
                    clock, logger, cancellationToken);
            }
        }
    }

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

    /// <returns>O motivo de uma recusa definitiva do provedor.</returns>
    private static async Task<string?> SendAsync(
        ZelarDbContext database, IPushSender sender, Outgoing outgoing, TimeProvider clock,
        CancellationToken cancellationToken)
    {
        if (await sender.SendAsync(outgoing.Message, cancellationToken) != PushResult.InvalidToken)
        {
            return null;
        }

        var now = clock.GetUtcNow();
        await database.Devices.Where(device => device.Id == outgoing.Delivery.DeviceId)
            .ExecuteUpdateAsync(set => set.SetProperty(device => device.RevokedAt, now), cancellationToken);
        return "invalid_token";
    }
}
