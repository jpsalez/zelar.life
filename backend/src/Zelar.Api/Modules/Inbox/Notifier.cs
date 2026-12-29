using Microsoft.EntityFrameworkCore;
using Zelar.Api.Data;
using Zelar.Api.Modules.Team;

namespace Zelar.Api.Modules.Inbox;

/// <summary>Um fato a avisar. O texto é montado por regra e não leva texto livre de saúde.</summary>
public record Notice(
    Guid PatientId, InboxKind Kind, string SubjectType, string SubjectId, string DedupKey, string Title,
    string Detail, DateTimeOffset HappenedAt, bool? Pending = null);

/// <summary>
/// Único ponto que grava e resolve avisos. Chamado dentro da transação de quem gera o fato, com o paciente travado;
/// quem chama grava.
/// </summary>
public static partial class Notifier
{
    public static async Task NotifyAsync(
        ZelarDbContext database, Notice notice, IEnumerable<Guid> recipients, DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        var alreadyNotified = await database.InboxItems
            .Where(item => item.DedupKey == notice.DedupKey)
            .Select(item => item.RecipientUserId)
            .ToListAsync(cancellationToken);
        var items = recipients.Except(alreadyNotified).Select(recipient => new InboxItem
        {
            RecipientUserId = recipient,
            PatientId = notice.PatientId,
            Kind = notice.Kind,
            SubjectType = notice.SubjectType,
            SubjectId = notice.SubjectId,
            Title = notice.Title,
            Detail = notice.Detail,
            Link = InboxRules.LinkOf(notice.SubjectType),
            HappenedAt = notice.HappenedAt,
            CreatedAt = now,
            Pending = notice.Pending ?? InboxRules.IsPending(notice.Kind),
            Alert = InboxRules.IsAlert(notice.Kind),
            DedupKey = notice.DedupKey,
        }).ToList();
        database.AddRange(items);
        // O resumo do dia fica só na Caixa.
        if (notice.Kind != InboxKind.DailySummary)
        {
            await QueuePushAsync(database, items, PushSignal.Notice, now, cancellationToken);
        }
    }

    /// <summary>Assunto resolvido sai de todas as caixas, ou só da de <paramref name="recipient"/>.</summary>
    public static async Task ResolveAsync(
        ZelarDbContext database, string subjectType, IReadOnlyCollection<string> subjectIds, DateTimeOffset now,
        CancellationToken cancellationToken, InboxKind? kind = null, Guid? recipient = null)
    {
        var items = await Subject(database, subjectType, subjectIds, kind)
            .Where(item => item.ResolvedAt == null
                && (recipient == null || item.RecipientUserId == recipient))
            .ToListAsync(cancellationToken);
        await CloseAsync(database, items, now, cancellationToken);
    }

    /// <summary>Apaga o aviso de um fato desfeito, para que ele possa ser dado de novo.</summary>
    public static async Task RetractAsync(
        ZelarDbContext database, string subjectType, string subjectId, InboxKind kind,
        CancellationToken cancellationToken) =>
        database.RemoveRange(
            await Subject(database, subjectType, [subjectId], kind).ToListAsync(cancellationToken));

    /// <summary>Volta a pedir ação, quando quem resolveu desfez, a quem ainda pode agir.</summary>
    public static async Task ReopenAsync(
        ZelarDbContext database, Guid patientId, string subjectType, string subjectId, InboxKind kind,
        CancellationToken cancellationToken)
    {
        var actors = await MembersAsync(
            database, patientId, Guid.Empty, cancellationToken, InboxRules.ActorOf(kind)!.Value);
        var items = await Subject(database, subjectType, [subjectId], kind)
            .Where(item => actors.Contains(item.RecipientUserId))
            .ToListAsync(cancellationToken);
        foreach (var item in items)
        {
            item.ResolvedAt = null;
            item.Outcome = null;
        }
    }

    /// <summary>Quem perde um papel não fica com pendências que não pode mais atender.</summary>
    public static async Task ResolveLostRolesAsync(
        ZelarDbContext database, Guid patientId, Guid userId, Role[] roles, DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        var pending = await database.InboxItems
            .Where(item => item.PatientId == patientId && item.RecipientUserId == userId && item.Pending
                && item.ResolvedAt == null)
            .ToListAsync(cancellationToken);
        var lost = pending
            .Where(item => InboxRules.ActorOf(item.Kind) is { } actor && !roles.Contains(actor))
            .ToList();
        await CloseAsync(database, lost, now, cancellationToken);
    }

    private static IQueryable<InboxItem> Subject(
        ZelarDbContext database, string subjectType, IReadOnlyCollection<string> subjectIds, InboxKind? kind) =>
        database.InboxItems.Where(item => item.SubjectType == subjectType && subjectIds.Contains(item.SubjectId)
            && (kind == null || item.Kind == kind));

    /// <summary>
    /// O push que ainda estava na fila não sai mais. O e-mail confere a emergência na hora de sair: o aviso substituído
    /// por um toque novo não o cancela.
    /// </summary>
    public static async Task CloseAsync(
        ZelarDbContext database, List<InboxItem> items, DateTimeOffset now, CancellationToken cancellationToken)
    {
        if (items.Count == 0)
        {
            return;
        }

        items.ForEach(item => item.ResolvedAt = now);
        var ids = items.Select(item => item.Id).ToList();
        var queued = await database.Deliveries
            .Where(delivery => ids.Contains(delivery.InboxItemId) && delivery.Channel == DeliveryChannel.Push
                && delivery.Status == DeliveryStatus.Queued)
            .ToListAsync(cancellationToken);
        queued.ForEach(delivery => delivery.Status = DeliveryStatus.Canceled);
    }

    /// <summary>Os membros ativos com algum dos papéis; quem fez a ação não é avisado dela.</summary>
    private static async Task<Guid[]> MembersAsync(
        ZelarDbContext database, Guid patientId, Guid actorId, CancellationToken cancellationToken,
        params Role[] roles)
    {
        var members = await database.Memberships.AsNoTracking()
            .Where(member => member.PatientId == patientId && member.RemovedAt == null && member.UserId != actorId)
            .ToListAsync(cancellationToken);
        return [.. members.Where(member => member.Roles.Intersect(roles).Any()).Select(member => member.UserId)];
    }

    private static async Task<string> NameAsync(
        ZelarDbContext database, Guid userId, CancellationToken cancellationToken) =>
        (await database.Users.FindAsync([userId], cancellationToken))!.Name;
}
