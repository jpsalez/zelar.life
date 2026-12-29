using Microsoft.EntityFrameworkCore;
using Zelar.Api.Common;
using Zelar.Api.Data;
using Zelar.Api.Modules.Emergency;
using Zelar.Api.Modules.Team;

namespace Zelar.Api.Modules.Inbox;

/// <summary>Os envios de e-mail da fila. Hoje só a emergência sem resposta passa por ela.</summary>
public static class EmailOutbox
{
    // Uns cinco minutos, para passar por uma queda curta do servidor de e-mail.
    private const int MaxAttempts = 10;
    private static readonly TimeSpan Retry = TimeSpan.FromSeconds(30);

    // Cada envio pode levar 30 s: mais que isto passaria da reserva, e outra instância os repetiria.
    private const int BatchSize = 3;

    private const string Subject = "Emergência sem resposta no Zelar";

    private record Outgoing(Delivery Delivery, string To, string Body);

    public static async Task SendDueAsync(
        ZelarDbContext database, IEmailSender sender, string? webUrl, TimeProvider clock, ILogger logger,
        CancellationToken cancellationToken)
    {
        while (await DeliveryQueue.ClaimAsync(database, DeliveryChannel.Email, BatchSize, clock.GetUtcNow(), cancellationToken)
            is { Count: > 0 } claimed)
        {
            var sendable = await SendableAsync(database, claimed, webUrl, cancellationToken);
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
    /// Confere de novo na hora de enviar: o disparo ainda sem resposta e quem recebe ainda responsável. O e-mail
    /// não precisa estar confirmado: a emergência não espera por isso.
    /// </summary>
    private static async Task<List<Outgoing>> SendableAsync(
        ZelarDbContext database, List<Guid> claimed, string? webUrl, CancellationToken cancellationToken)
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
            select new { delivery, item.HappenedAt, patient.Nickname, patient.TimeZone, user.Email, member.Roles })
            .ToListAsync(cancellationToken);
        return
        [
            .. rows.Where(row => row.Roles.Contains(Role.Responsible)).Select(row => new Outgoing(
                row.delivery, row.Email,
                Body(row.Nickname, PatientTime.Clock(row.HappenedAt, row.TimeZone), webUrl))),
        ];
    }

    // O apelido fica fora do assunto, que aparece no log do envio simulado.
    private static string Body(string nickname, string time, string? webUrl) =>
        $"{nickname}: emergência às {time} sem resposta.\n\nAbra o Zelar ou ligue.\n{webUrl}";

    private static async Task<string?> SendAsync(
        IEmailSender sender, Outgoing outgoing, CancellationToken cancellationToken)
    {
        await sender.SendAsync(outgoing.To, Subject, outgoing.Body, cancellationToken);
        return null;
    }
}
