using System.Text.Json;
using Zelar.Api.Common;
using Zelar.Api.Data;
using Zelar.Api.Modules.Assistant;
using Zelar.Api.Modules.Team;

namespace Zelar.Api.Modules.Shopping;

/// <summary>
/// As escritas da Reposição pelas telas, pela Caixa e pela fila do aparelho: travam o paciente, auditam e gravam.
/// Qualquer membro escreve; pela fila, também quem era membro na hora do toque (contrato 10.7).
/// </summary>
public static class ShoppingWriter
{
    /// <returns><c>Action</c> é nulo quando nada mudou na lista.</returns>
    public static async Task<(SupplyResponse Supply, string? Action)> AddAsync(
        ZelarDbContext database, Guid userId, Guid patientId, SupplyDraft draft, bool fromOutbox,
        DateTimeOffset now, CancellationToken cancellationToken)
    {
        await using var transaction = await database.BeginOrJoinAsync(cancellationToken);
        await PatientAccess.LockToRecordAsync(
            database, userId, patientId, fromOutbox ? draft.CreatedAt ?? now : null, cancellationToken);
        var (item, action, before) = await ShoppingRules.AddAsync(
            database, userId, patientId, draft, database.Via, now, cancellationToken);
        if (action is not null)
        {
            Audit(database, userId, item, action, now, before);
        }

        await database.SaveNewAsync("PK_ShoppingItems", cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        var supply = await ShoppingQueries.ResponseAsync(database, item, cancellationToken);
        return (supply with { AlreadyListed = item.Id != draft.Id }, action);
    }

    public static Task<(SupplyResponse Supply, bool Changed)> EditAsync(
        ZelarDbContext database, Guid userId, Guid patientId, Guid itemId, SupplyChange change,
        DateTimeOffset now, CancellationToken cancellationToken) =>
        ChangeAsync(
            database, userId, patientId, itemId, null, "update", now,
            async (item, member) => item.Version == change.Version
                ? await ShoppingRules.EditAsync(
                    database, item, userId, member.Roles, change, now, cancellationToken)
                : throw new ApiError(
                    409, "conflict", "Alguém alterou este item antes de você. Confira e tente de novo.",
                    await ShoppingQueries.ResponseAsync(database, item, cancellationToken)),
            cancellationToken);

    /// <summary>
    /// "Eu compro" ou "Chegou", com a hora do toque, nunca anterior ao item. Quem já saiu da equipe não assume: o
    /// item ficaria preso com quem não pode mais soltá-lo.
    /// </summary>
    public static Task<(SupplyResponse Supply, bool Changed)> ActAsync(
        ZelarDbContext database, Guid userId, Guid patientId, QueuedSupplyAction action, bool fromOutbox,
        DateTimeOffset now, CancellationToken cancellationToken)
    {
        var at = ShoppingChecks.LaunchedAt(action.At, now);
        var claims = action.Action == SupplyAction.Claim;
        return ChangeAsync(
            database, userId, patientId, action.Id, fromOutbox ? at : null, claims ? "claim" : "complete", now,
            async (item, member) =>
            {
                var tappedAt = at < item.CreatedAt ? item.CreatedAt : at;
                return claims
                    ? !member.Removed
                        && await ShoppingRules.ClaimAsync(database, item, userId, tappedAt, cancellationToken)
                    : await ShoppingRules.CompleteAsync(database, item, userId, tappedAt, now, cancellationToken);
            },
            cancellationToken);
    }

    public static Task<(SupplyResponse Supply, bool Changed)> ReleaseAsync(
        ZelarDbContext database, Guid userId, Guid patientId, Guid itemId, DateTimeOffset now,
        CancellationToken cancellationToken) =>
        ChangeAsync(
            database, userId, patientId, itemId, null, "release", now,
            (item, _) => ShoppingRules.ReleaseAsync(database, item, userId, cancellationToken), cancellationToken);

    /// <summary>Volta a última passagem, "Chegou" ou "Eu compro", de quem a fez.</summary>
    public static Task<(SupplyResponse Supply, bool Changed)> UndoAsync(
        ZelarDbContext database, Guid userId, Guid patientId, Guid itemId, DateTimeOffset now,
        CancellationToken cancellationToken) =>
        ChangeAsync(
            database, userId, patientId, itemId, null, "undo", now,
            async (item, _) =>
            {
                await (item.Status == ShoppingStatus.Done
                    ? ShoppingRules.UndoCompleteAsync(
                        database, item, userId, now, ShoppingRules.UndoWindow, cancellationToken)
                    : ShoppingRules.UndoClaimAsync(
                        database, item, userId, now, ShoppingRules.UndoWindow, cancellationToken));
                return true;
            },
            cancellationToken);

    public static Task<(SupplyResponse Supply, bool Changed)> RemoveAsync(
        ZelarDbContext database, Guid userId, Guid patientId, Guid itemId, DateTimeOffset now,
        CancellationToken cancellationToken) =>
        ChangeAsync(
            database, userId, patientId, itemId, null, "delete", now,
            (item, member) => ShoppingRules.RemoveAsync(
                database, item, userId, member.Roles, now, cancellationToken),
            cancellationToken);

    public static object Snapshot(ShoppingItem item) =>
        new { item.Title, item.Quantity, item.Notes, item.Urgent, item.Status };

    /// <summary>O que o assistente gravou, para a auditoria e o cartão dele.</summary>
    public static Change ChangeOf(string auditAction, ShoppingItem item, object? before = null) => new(
        auditAction, nameof(ShoppingItem), item.Id,
        JsonSerializer.SerializeToNode(Snapshot(item), ApiJson.Options),
        before is null ? null : JsonSerializer.SerializeToNode(before, ApiJson.Options));

    private record Member(Role[] Roles, bool Removed);

    /// <param name="queuedAt">A hora do toque, quando veio da fila do aparelho.</param>
    private static async Task<(SupplyResponse Supply, bool Changed)> ChangeAsync(
        ZelarDbContext database, Guid userId, Guid patientId, Guid itemId, DateTimeOffset? queuedAt,
        string auditAction, DateTimeOffset now, Func<ShoppingItem, Member, Task<bool>> change,
        CancellationToken cancellationToken)
    {
        await using var transaction = await database.BeginOrJoinAsync(cancellationToken);
        var (_, roles, removedAt) = await PatientAccess.LockToRecordAsync(
            database, userId, patientId, queuedAt, cancellationToken);
        var item = await ShoppingRules.FindAsync(database, patientId, itemId, cancellationToken);
        var before = Snapshot(item);
        var changed = await change(item, new(roles, removedAt is not null));
        if (changed)
        {
            Audit(database, userId, item, auditAction, now, before);
        }

        // Mesmo sem mudança: a Caixa grava junto o desfecho do aviso.
        await database.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return (await ShoppingQueries.ResponseAsync(database, item, cancellationToken), changed);
    }

    private static void Audit(
        ZelarDbContext database, Guid userId, ShoppingItem item, string action, DateTimeOffset now,
        object? before = null) =>
        database.AddAudit(item.PatientId, userId, action, nameof(ShoppingItem), item.Id, now, before, Snapshot(item));
}
