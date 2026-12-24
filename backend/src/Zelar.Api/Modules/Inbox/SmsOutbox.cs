using Microsoft.EntityFrameworkCore;
using Zelar.Api.Common;
using Zelar.Api.Data;
using Zelar.Api.Modules.Emergency;
using Zelar.Api.Modules.Team;

namespace Zelar.Api.Modules.Inbox;

/// <summary>Os envios de SMS da fila. Hoje só a emergência sem resposta manda SMS.</summary>
public static class SmsOutbox
{
    private const int MaxAttempts = 3;
    private static readonly TimeSpan Retry = TimeSpan.FromSeconds(10);

    private record Outgoing(Delivery Delivery, string Phone, string Text);

    public static async Task SendDueAsync(
        ZelarDbContext database, ISmsSender sender, TimeProvider clock, ILogger logger,
        CancellationToken cancellationToken)
    {
        while (await DeliveryQueue.ClaimAsync(database, DeliveryChannel.Sms, clock.GetUtcNow(), cancellationToken)
            is { Count: > 0 } claimed)
        {
            var sendable = await SendableAsync(database, claimed, cancellationToken);
            await DeliveryQueue.CancelAsync(
                database, [.. claimed.Except(sendable.Select(outgoing => outgoing.Delivery.Id))], cancellationToken);
            foreach (var outgoing in sendable)
            {
                await DeliveryQueue.AttemptAsync(
                    database, outgoing.Delivery, () => SendAsync(sender, outgoing, cancellationToken), MaxAttempts,
                    Retry, clock, logger, cancellationToken);
            }
        }
    }

    /// <summary>
    /// Confere de novo na hora de enviar: o disparo ainda sem resposta e quem recebe ainda responsável.
    /// </summary>
    private static async Task<List<Outgoing>> SendableAsync(
        ZelarDbContext database, List<Guid> claimed, CancellationToken cancellationToken)
    {
        var unanswered = database.Unanswered();
        var rows = await (
            from delivery in database.Deliveries.AsNoTracking()
            where claimed.Contains(delivery.Id)
            join item in database.InboxItems on delivery.InboxItemId equals item.Id
            join patient in database.Patients on item.PatientId equals patient.Id
            join user in database.Users on item.RecipientUserId equals user.Id
            join member in database.Memberships on new { item.PatientId, UserId = user.Id }
                equals new { member.PatientId, member.UserId }
            where member.RemovedAt == null
                && unanswered.Any(sent => item.DedupKey == Notifier.EmergencyKeyPrefix + sent.Id.ToString())
            select new { delivery, item.HappenedAt, patient.Nickname, patient.TimeZone, user.Phone, member.Roles })
            .ToListAsync(cancellationToken);
        return
        [
            .. rows.Where(row => row.Roles.Contains(Role.Responsible)).Select(row => new Outgoing(
                row.delivery, row.Phone,
                SmsText.UnansweredEmergency(row.Nickname, PatientTime.Clock(row.HappenedAt, row.TimeZone)))),
        ];
    }

    private static async Task<string?> SendAsync(
        ISmsSender sender, Outgoing outgoing, CancellationToken cancellationToken)
    {
        // O cadastro já exige o celular com DDD; isto protege de um dado que chegou por outro caminho.
        if (outgoing.Phone.Length is not (10 or 11) || !outgoing.Phone.All(char.IsAsciiDigit))
        {
            return "invalid_phone";
        }

        await sender.SendAsync(new(outgoing.Delivery.Id, outgoing.Phone, outgoing.Text), cancellationToken);
        return null;
    }
}
