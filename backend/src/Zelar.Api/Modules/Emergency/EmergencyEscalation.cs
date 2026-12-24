using Microsoft.EntityFrameworkCore;
using Zelar.Api.Common;
using Zelar.Api.Data;
using Zelar.Api.Jobs;
using Zelar.Api.Modules.Inbox;
using Zelar.Api.Modules.Team;

namespace Zelar.Api.Modules.Emergency;

/// <summary>
/// Contrato 7.3: sem resposta em 2 min, SMS aos responsáveis. Conta do recebimento de cada disparo, para um toque
/// novo não adiar o SMS do anterior.
/// </summary>
public static class EmergencyEscalation
{
    private static readonly TimeSpan Wait = TimeSpan.FromMinutes(2);

    // Sem teto, disparos novos a cada 2 min cobrariam sem fim.
    private const int MaxSmsPerHour = 5;
    private static readonly TimeSpan CapWindow = TimeSpan.FromHours(1);

    private record Sms(Guid RecipientUserId, string SubjectId, DeliveryStatus Status, DateTimeOffset? SentAt);

    /// <returns>Se pôs algum SMS na fila.</returns>
    public static async Task<bool> RunAsync(
        ZelarDbContext database, DateTimeOffset now, ILogger logger, CancellationToken cancellationToken)
    {
        var queued = false;
        var due = database.Unanswered().Where(sent => sent.EscalatedAt == null && sent.ReceivedAt <= now - Wait);
        await PatientJobs.ForEachAsync(database, due.Select(sent => sent.PatientId), logger, async patient =>
        {
            var lines = await due.Where(sent => sent.PatientId == patient.Id)
                .OrderBy(sent => sent.ReceivedAt)
                .ToListAsync(cancellationToken);
            foreach (var line in lines)
            {
                queued |= await EscalateAsync(database, line, now, cancellationToken);
                // O disparo seguinte precisa enxergar os SMS deste.
                await database.SaveChangesAsync(cancellationToken);
            }
        }, cancellationToken);
        return queued;
    }

    private static async Task<bool> EscalateAsync(
        ZelarDbContext database, Emergency line, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var subjectId = (line.MergedIntoId ?? line.Id).ToString();
        var hourAgo = now - CapWindow;
        var sms = await QueuedOrSentSmsAsync(
            database, line.PatientId, line.ReceivedAt < hourAgo ? line.ReceivedAt : hourAgo, cancellationToken);
        // Um SMS na fila ainda pode ser cancelado, e só o que saiu cobre um disparo: a próxima rodada reavalia.
        if (sms.Exists(other => other.SubjectId == subjectId && other.Status == DeliveryStatus.Queued))
        {
            return false;
        }

        // O SMS é pago: um enviado depois do disparo o cobre, e cada pessoa tem um teto por hora.
        var covered = sms.Where(other => other.SubjectId == subjectId && other.SentAt > line.ReceivedAt)
            .Select(other => other.RecipientUserId);
        var capped = sms.Where(other => other.Status == DeliveryStatus.Queued || other.SentAt > hourAgo)
            .GroupBy(other => other.RecipientUserId)
            .Where(group => group.Count() >= MaxSmsPerHour)
            .Select(group => group.Key);
        var notices = await ResponsibleNoticesAsync(database, line, [.. covered.Union(capped)], cancellationToken);
        database.AddRange(notices.Select(notice => new Delivery
        {
            InboxItemId = notice,
            Channel = DeliveryChannel.Sms,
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
            After = $$"""{"sms":{{notices.Count}}}""",
            At = now,
        });
        return notices.Count > 0;
    }

    /// <summary>Os SMS de emergência do paciente na fila ou enviados desde <paramref name="since"/>.</summary>
    private static Task<List<Sms>> QueuedOrSentSmsAsync(
        ZelarDbContext database, Guid patientId, DateTimeOffset since, CancellationToken cancellationToken) =>
        (from delivery in database.Deliveries
         where delivery.Channel == DeliveryChannel.Sms
             && (delivery.Status == DeliveryStatus.Queued || delivery.SentAt >= since)
         join item in database.InboxItems on delivery.InboxItemId equals item.Id
         where item.PatientId == patientId && item.SubjectType == SubjectTypes.Emergency
         select new Sms(item.RecipientUserId, item.SubjectId, delivery.Status, delivery.SentAt))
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
