using Microsoft.EntityFrameworkCore;
using Zelar.Api.Common;
using Zelar.Api.Data;
using Zelar.Api.Modules.Inbox;
using Zelar.Api.Modules.Team;

namespace Zelar.Api.Modules.Shopping;

/// <summary>
/// As mudanças de estado da Reposição (contrato 4.1), iguais nas telas, na fila e no assistente. Chamadas com o
/// paciente travado; quem chama audita e grava.
/// </summary>
public static class ShoppingRules
{
    /// <summary>A tela mostra 8 s; o servidor dá folga para o toque que demora a chegar.</summary>
    public static readonly TimeSpan UndoWindow = TimeSpan.FromMinutes(1);

    /// <returns>
    /// O item que ficou na lista e o que a auditoria registra dele: nada no reenvio do mesmo id e no repetido que
    /// não trouxe novidade; no repetido que trouxe, também como o item estava.
    /// </returns>
    public static async Task<(ShoppingItem Item, string? Action, object? Before)> AddAsync(
        ZelarDbContext database, Guid userId, Guid patientId, SupplyDraft draft, AuditVia via, DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        var item = ShoppingChecks.Build(userId, patientId, draft, via, now);
        if (await database.ShoppingItems.FindAsync([draft.Id], cancellationToken) is { } resent)
        {
            return await ResentAsync(database, resent, item, cancellationToken);
        }

        await PatientAccess.RequireConsentAsync(database, patientId, cancellationToken);
        await ShoppingChecks.CheckMedicationAsync(database, patientId, draft.MedicationId, cancellationToken);
        var listed = await database.ShoppingItems.SingleOrDefaultAsync(
            other => other.PatientId == patientId && other.NormalizedTitle == item.NormalizedTitle
                && (other.Status == ShoppingStatus.Open || other.Status == ShoppingStatus.Claimed),
            cancellationToken);
        database.Add(item);
        if (listed is not null)
        {
            (item.Status, item.RemovedAt, item.MergedIntoId) = (ShoppingStatus.Removed, now, listed.Id);
            var before = ShoppingWriter.Snapshot(listed);
            return await MergeAsync(database, listed, item, userId, now, cancellationToken)
                ? (listed, "update", before)
                : (listed, null, null);
        }

        if (item.Urgent)
        {
            await Notifier.SupplyUrgentAsync(database, item, userId, item.CreatedAt, now, cancellationToken);
        }

        return (item, "create", null);
    }

    /// <summary>Só o autor e o responsável editam. A versão é conferida por quem chama, que tem a resposta.</summary>
    public static async Task<bool> EditAsync(
        ZelarDbContext database, ShoppingItem item, Guid userId, Role[] roles, SupplyChange change,
        DateTimeOffset now, CancellationToken cancellationToken)
    {
        await PatientAccess.RequireConsentAsync(database, item.PatientId, cancellationToken);
        ShoppingChecks.RequireOwner(item, userId, roles);
        ShoppingChecks.RequireListed(item);
        var (title, normalized, quantity, notes) = ShoppingChecks.Fields(change.Title, change.Quantity, change.Notes);
        if (normalized != item.NormalizedTitle
            && await IsListedAsync(database, item.PatientId, normalized, cancellationToken))
        {
            throw new ApiError(409, "item_already_listed", $"{title} já está na lista.");
        }

        var before = (item.Title, item.Quantity, item.Notes, item.Urgent);
        (item.Title, item.NormalizedTitle, item.Quantity, item.Notes) = (title, normalized, quantity, notes);
        await SetUrgentAsync(database, item, change.Urgent, userId, now, cancellationToken);
        return before != (item.Title, item.Quantity, item.Notes, item.Urgent);
    }

    /// <summary>"Eu compro": vale o primeiro que o servidor receber.</summary>
    /// <param name="at">A hora do toque.</param>
    public static async Task<bool> ClaimAsync(
        ZelarDbContext database, ShoppingItem item, Guid userId, DateTimeOffset at,
        CancellationToken cancellationToken)
    {
        await PatientAccess.RequireConsentAsync(database, item.PatientId, cancellationToken);
        // Também depois de "Chegou": a fila reenvia o toque que já valeu.
        if (item.ClaimedByUserId == userId && item.Status != ShoppingStatus.Removed)
        {
            return false;
        }

        if (item.Status == ShoppingStatus.Claimed)
        {
            var name = await database.Users.Where(user => user.Id == item.ClaimedByUserId)
                .Select(user => user.Name)
                .SingleAsync(cancellationToken);
            throw new ApiError(409, "already_claimed", $"{name} já assumiu.");
        }

        ShoppingChecks.RequireListed(item);
        (item.Status, item.ClaimedByUserId, item.ClaimedAt) = (ShoppingStatus.Claimed, userId, at);
        return true;
    }

    /// <summary>"Não vou conseguir": só de quem assumiu.</summary>
    public static async Task<bool> ReleaseAsync(
        ZelarDbContext database, ShoppingItem item, Guid userId, CancellationToken cancellationToken)
    {
        await PatientAccess.RequireConsentAsync(database, item.PatientId, cancellationToken);
        if (item.Status == ShoppingStatus.Open)
        {
            return false;
        }

        ShoppingChecks.RequireListed(item);
        if (item.ClaimedByUserId != userId)
        {
            throw new ApiError(403, "forbidden", "Só quem assumiu pode soltar o item.");
        }

        Unclaim(item);
        return true;
    }

    /// <summary>"Chegou", mesmo sem ninguém ter assumido. No segundo, fica o primeiro.</summary>
    /// <param name="at">A hora do toque.</param>
    public static async Task<bool> CompleteAsync(
        ZelarDbContext database, ShoppingItem item, Guid userId, DateTimeOffset at, DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        await PatientAccess.RequireConsentAsync(database, item.PatientId, cancellationToken);
        if (item.Status == ShoppingStatus.Done)
        {
            return false;
        }

        ShoppingChecks.RequireListed(item);
        (item.Status, item.DoneByUserId, item.DoneAt) = (ShoppingStatus.Done, userId, at);
        await ResolveNoticeAsync(database, item, now, cancellationToken);
        return true;
    }

    /// <summary>Volta o "Chegou" de quem o deu.</summary>
    /// <param name="window">Nulo quando o prazo é o de quem chama.</param>
    public static async Task UndoCompleteAsync(
        ZelarDbContext database, ShoppingItem item, Guid userId, DateTimeOffset now, TimeSpan? window,
        CancellationToken cancellationToken)
    {
        await PatientAccess.RequireConsentAsync(database, item.PatientId, cancellationToken);
        if (item.Status != ShoppingStatus.Done || item.DoneByUserId != userId)
        {
            throw NothingToUndo();
        }

        ShoppingChecks.CheckWindow(item.DoneAt!.Value, now, window);
        if (await IsListedAsync(database, item.PatientId, item.NormalizedTitle, cancellationToken))
        {
            throw new ApiError(409, "conflict", "Já há outro item aberto com este nome.");
        }

        item.Status = item.ClaimedByUserId is null ? ShoppingStatus.Open : ShoppingStatus.Claimed;
        (item.DoneByUserId, item.DoneAt) = (null, null);
        await Notifier.SupplyReopenedAsync(database, item.Id, cancellationToken);
    }

    /// <summary>Volta o "Eu compro" de quem o deu.</summary>
    public static async Task UndoClaimAsync(
        ZelarDbContext database, ShoppingItem item, Guid userId, DateTimeOffset now, TimeSpan? window,
        CancellationToken cancellationToken)
    {
        await PatientAccess.RequireConsentAsync(database, item.PatientId, cancellationToken);
        if (item.Status != ShoppingStatus.Claimed || item.ClaimedByUserId != userId)
        {
            throw NothingToUndo();
        }

        ShoppingChecks.CheckWindow(item.ClaimedAt!.Value, now, window);
        Unclaim(item);
    }

    /// <summary>Exclusão lógica, só pelo autor e pelo responsável; repetir não muda nada.</summary>
    public static async Task<bool> RemoveAsync(
        ZelarDbContext database, ShoppingItem item, Guid userId, Role[] roles, DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        await PatientAccess.RequireConsentAsync(database, item.PatientId, cancellationToken);
        ShoppingChecks.RequireOwner(item, userId, roles);
        if (item.Status == ShoppingStatus.Removed)
        {
            return false;
        }

        ShoppingChecks.RequireListed(item);
        (item.Status, item.RemovedAt) = (ShoppingStatus.Removed, now);
        await ResolveNoticeAsync(database, item, now, cancellationToken);
        return true;
    }

    /// <summary>Quem perde o acesso solta o que assumiu; o que concluiu continua com o nome (contrato 1.7).</summary>
    public static async Task ReleaseAllAsync(
        ZelarDbContext database, Guid patientId, Guid userId, Guid actorId, DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        var claimed = await database.ShoppingItems
            .Where(item => item.PatientId == patientId && item.Status == ShoppingStatus.Claimed
                && item.ClaimedByUserId == userId)
            .ToListAsync(cancellationToken);
        foreach (var item in claimed)
        {
            Unclaim(item);
            database.AddAudit(patientId, actorId, "release", nameof(ShoppingItem), item.Id, now);
        }
    }

    /// <summary>O item do paciente; pelo id de um repetido, o que já estava na lista.</summary>
    public static async Task<ShoppingItem> FindAsync(
        ZelarDbContext database, Guid patientId, Guid itemId, CancellationToken cancellationToken)
    {
        var item = await database.ShoppingItems.SingleOrDefaultAsync(
            entity => entity.Id == itemId && entity.PatientId == patientId, cancellationToken)
            ?? throw ApiError.NotFound();
        return await ListedAsync(database, item, cancellationToken);
    }

    /// <summary>Só o mesmo nome é reenvio: outro item com o id já usado não pode passar por gravado.</summary>
    private static async Task<(ShoppingItem Item, string? Action, object? Before)> ResentAsync(
        ZelarDbContext database, ShoppingItem resent, ShoppingItem sent, CancellationToken cancellationToken)
    {
        if (resent.PatientId != sent.PatientId || resent.CreatedByUserId != sent.CreatedByUserId)
        {
            throw ClientIds.InUse();
        }

        var listed = await ListedAsync(database, resent, cancellationToken);
        return resent.NormalizedTitle == sent.NormalizedTitle
            ? (listed, null, null)
            : throw new ApiError(
                409, "conflict", "Este envio já foi gravado com outro item.",
                await ShoppingQueries.ResponseAsync(database, listed, cancellationToken));
    }

    private static async Task<ShoppingItem> ListedAsync(
        ZelarDbContext database, ShoppingItem item, CancellationToken cancellationToken) =>
        item.MergedIntoId is { } listedId
            ? (await database.ShoppingItems.FindAsync([listedId], cancellationToken))!
            : item;

    /// <summary>Junta ao que existe: preenche o que estava vazio e, se veio urgente, torna urgente.</summary>
    private static async Task<bool> MergeAsync(
        ZelarDbContext database, ShoppingItem listed, ShoppingItem repeated, Guid userId, DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        var before = (listed.Quantity, listed.Notes, listed.MedicationId, listed.Urgent);
        listed.Quantity ??= repeated.Quantity;
        listed.Notes ??= repeated.Notes;
        listed.MedicationId ??= repeated.MedicationId;
        await SetUrgentAsync(database, listed, listed.Urgent || repeated.Urgent, userId, now, cancellationToken);
        return before != (listed.Quantity, listed.Notes, listed.MedicationId, listed.Urgent);
    }

    /// <summary>Virar urgente avisa na hora; deixar de ser tira o aviso, para ele poder ser dado de novo.</summary>
    private static async Task SetUrgentAsync(
        ZelarDbContext database, ShoppingItem item, bool urgent, Guid actorId, DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        if (urgent == item.Urgent)
        {
            return;
        }

        item.Urgent = urgent;
        if (urgent)
        {
            await Notifier.SupplyUrgentAsync(database, item, actorId, now, now, cancellationToken);
            return;
        }

        await Notifier.RetractAsync(
            database, SubjectTypes.Supply, item.Id.ToString(), InboxKind.SupplyItem, cancellationToken);
    }

    private static Task ResolveNoticeAsync(
        ZelarDbContext database, ShoppingItem item, DateTimeOffset now, CancellationToken cancellationToken) =>
        Notifier.ResolveAsync(database, SubjectTypes.Supply, [item.Id.ToString()], now, cancellationToken);

    private static Task<bool> IsListedAsync(
        ZelarDbContext database, Guid patientId, string normalizedTitle, CancellationToken cancellationToken) =>
        database.ShoppingItems.AnyAsync(
            item => item.PatientId == patientId && item.NormalizedTitle == normalizedTitle
                && (item.Status == ShoppingStatus.Open || item.Status == ShoppingStatus.Claimed),
            cancellationToken);

    private static void Unclaim(ShoppingItem item) =>
        (item.Status, item.ClaimedByUserId, item.ClaimedAt) = (ShoppingStatus.Open, null, null);

    private static ApiError NothingToUndo() => new(409, "conflict", "Não há o que desfazer neste item.");
}
