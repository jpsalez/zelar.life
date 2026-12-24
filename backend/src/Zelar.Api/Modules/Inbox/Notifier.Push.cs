using Microsoft.EntityFrameworkCore;
using Zelar.Api.Data;

namespace Zelar.Api.Modules.Inbox;

public static partial class Notifier
{
    /// <summary>
    /// Cala o alarme ou conta o encerramento a quem ele tocou, uma vez por aviso. Antes de resolver os itens.
    /// </summary>
    public static async Task SignalEmergencyAsync(
        ZelarDbContext database, Guid emergencyId, PushSignal signal, DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        var alarmed = await Subject(database, SubjectTypes.Emergency, [emergencyId.ToString()], InboxKind.Emergency)
            .Where(item => item.ResolvedAt == null && item.Pending
                && !database.Deliveries.Any(sent => sent.InboxItemId == item.Id && sent.Signal == signal))
            .ToListAsync(cancellationToken);
        await QueuePushAsync(database, alarmed, signal, now, cancellationToken);
    }

    /// <summary>Um envio por aparelho ativo; quem manda é o serviço em segundo plano, depois do commit.</summary>
    private static async Task QueuePushAsync(
        ZelarDbContext database, IReadOnlyCollection<InboxItem> items, PushSignal signal, DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        if (items.Count == 0)
        {
            return;
        }

        var recipients = items.Select(item => item.RecipientUserId).ToList();
        var devices = await database.Devices.AsNoTracking()
            .Where(device => device.RevokedAt == null && recipients.Contains(device.UserId))
            .ToListAsync(cancellationToken);
        database.AddRange(
            from item in items
            join device in devices on item.RecipientUserId equals device.UserId
            select new Delivery
            {
                InboxItemId = item.Id,
                Channel = DeliveryChannel.Push,
                DeviceId = device.Id,
                Signal = signal,
                NextAttemptAt = now,
            });
    }
}
