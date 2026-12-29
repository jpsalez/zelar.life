using Microsoft.EntityFrameworkCore;
using Zelar.Api.Common;
using Zelar.Api.Data;
using Zelar.Api.Jobs;
using Zelar.Api.Modules.Inbox;
using Zelar.Api.Modules.Team;

namespace Zelar.Api.Modules.Emergency;

/// <summary>
/// Contrato 7.3: sem resposta em 2 min, e-mail aos responsáveis. Conta do recebimento de cada disparo, para um toque
/// novo não adiar o e-mail do anterior.
/// </summary>
public static class EmergencyEscalation
{
    private static readonly TimeSpan Wait = TimeSpan.FromMinutes(2);

    // Sem teto, disparos novos a cada 2 min encheriam a caixa de e-mail sem fim.
    private const int MaxEmailsPerHour = 5;
    private static readonly TimeSpan CapWindow = TimeSpan.FromHours(1);

    private record EmergencyNotice(Guid RecipientUserId, string SubjectId, DeliveryStatus Status, DateTimeOffset? SentAt);

    /// <returns>Se pôs algum e-mail na fila.</returns>
    public static async Task<bool> RunAsync(
        ZelarDbContext database, DateTimeOffset now, ILogger logger, CancellationToken cancellationToken)
    {
        var queued = false;
        var due = Waiting(database).Where(sent => sent.ReceivedAt <= now - Wait);
        await PatientJobs.ForEachAsync(database, due.Select(sent => sent.PatientId), logger, async patient =>
        {
            var lines = await due.Where(sent => sent.PatientId == patient.Id)
                .OrderBy(sent => sent.ReceivedAt)
                .ToListAsync(cancellationToken);
            foreach (var line in lines)
            {
                queued |= await EscalateAsync(database, line, now, cancellationToken);
                // O disparo seguinte precisa enxergar os e-mails deste.
                await database.SaveChangesAsync(cancellationToken);
            }
        }, cancellationToken);
        return queued;
    }

    public static async Task<DateTimeOffset?> NextAsync(
        ZelarDbContext database, CancellationToken cancellationToken) =>
        await Waiting(database).MinAsync(sent => (DateTimeOffset?)sent.ReceivedAt, cancellationToken) + Wait;

    private static IQueryable<Emergency> Waiting(ZelarDbContext database) =>
        database.Unanswered().Where(sent => sent.EscalatedAt == null);

    private static async Task<bool> EscalateAsync(
        ZelarDbContext database, Emergency line, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var subjectId = (line.MergedIntoId ?? line.Id).ToString();
        var hourAgo = now - CapWindow;
        var emails = await QueuedOrSentEmailsAsync(
            database, line.PatientId, line.ReceivedAt < hourAgo ? line.ReceivedAt : hourAgo, cancellationToken);
        // Um e-mail na fila ainda pode ser cancelado, e só o que saiu cobre um disparo: a próxima rodada reavalia.
        if (emails.Exists(other => other.SubjectId == subjectId && other.Status == DeliveryStatus.Queued))
        {
            return false;
        }

        // Um e-mail enviado depois do disparo o cobre, e cada pessoa tem um teto por hora.
        var covered = emails.Where(other => other.SubjectId == subjectId && other.SentAt > line.ReceivedAt)
            .Select(other => other.RecipientUserId);
        var capped = emails.Where(other => other.Status == DeliveryStatus.Queued || other.SentAt > hourAgo)
            .GroupBy(other => other.RecipientUserId)
            .Where(group => group.Count() >= MaxEmailsPerHour)
            .Select(group => group.Key);
        var notices = await ResponsibleNoticesAsync(database, line, [.. covered.Union(capped)], cancellationToken);
        database.AddRange(notices.Select(notice => new Delivery
        {
            InboxItemId = notice,
            Channel = DeliveryChannel.Email,
            NextAttemptAt = now,
        }));
        line.EscalatedAt = now;
        database.Add(new AuditEntry
        {
            PatientId = line.PatientId,
            Via = AuditVia.System,
            Action = "escalate",
            EntityType = nameof(Emergency),
            EntityId = line.Id,
            After = $$"""{"email":{{notices.Count}}}""",
            At = now,
        });
        return notices.Count > 0;
    }

    /// <summary>Os e-mails de emergência do paciente na fila ou enviados desde <paramref name="since"/>.</summary>
    private static Task<List<EmergencyNotice>> QueuedOrSentEmailsAsync(
        ZelarDbContext database, Guid patientId, DateTimeOffset since, CancellationToken cancellationToken) =>
        (from delivery in database.Deliveries
         where delivery.Channel == DeliveryChannel.Email
             && (delivery.Status == DeliveryStatus.Queued || delivery.SentAt >= since)
         join item in database.InboxItems on delivery.InboxItemId equals item.Id
         where item.PatientId == patientId && item.SubjectType == SubjectTypes.Emergency
         select new EmergencyNotice(item.RecipientUserId, item.SubjectId, delivery.Status, delivery.SentAt))
        .ToListAsync(cancellationToken);

    /// <summary>Os avisos deste disparo (que já excluem quem disparou) para quem é responsável.</summary>
    private static async Task<List<Guid>> ResponsibleNoticesAsync(
        ZelarDbContext database, Emergency line, List<Guid> skipped, CancellationToken cancellationToken)
    {
        var notices = await (
            from item in database.InboxItems
            where item.DedupKey == Notifier.EmergencyKey(line.Id) && !skipped.Contains(item.RecipientUserId)
            join member in database.Memberships on new { item.PatientId, UserId = item.RecipientUserId }
                equals new { member.PatientId, member.UserId }
            where member.RemovedAt == null
            select new { item.Id, member.Roles })
            .ToListAsync(cancellationToken);
        return [.. notices.Where(notice => notice.Roles.Contains(Role.Responsible)).Select(notice => notice.Id)];
    }
}
