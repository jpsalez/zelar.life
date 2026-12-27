using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using Zelar.Api.Common;
using Zelar.Api.Data;
using Zelar.Api.Modules.Assistant.Tools;
using Zelar.Api.Modules.Handoff;
using Zelar.Api.Modules.Plan;
using Zelar.Api.Modules.Records;
using Zelar.Api.Modules.Shopping;
using Zelar.Api.Modules.Team;

namespace Zelar.Api.Modules.Assistant;

/// <summary>
/// Desfaz tudo o que uma resposta gravou, ou nada, pela regra do módulo dono. A conversa fica como está.
/// </summary>
public class UndoSaved(ZelarDbContext database, TimeProvider clock)
{
    private const string Undone = "undone";

    public async Task<Message> UndoAsync(
        Guid patientId, Guid userId, Guid messageId, CancellationToken cancellationToken)
    {
        await using var transaction = await database.Database.BeginTransactionAsync(cancellationToken);
        var (_, roles, _) = await PatientAccess.LockToRecordAsync(
            database, userId, patientId, null, cancellationToken);
        var reply = await AssistantQueries.ReplyAsync(database, patientId, userId, messageId, cancellationToken);
        var actions = await database.AgentActions
            .Where(action => action.MessageId == reply.ReplyToId && action.UserId == userId && action.Level == 2)
            .OrderByDescending(action => action.Seq)
            .ToListAsync(cancellationToken);
        if (actions.Count == 0)
        {
            throw new ApiError(409, "conflict", "Não há o que desfazer nesta mensagem.");
        }

        var now = clock.GetUtcNow();
        foreach (var action in actions.Where(action => action.UndoneAt is null))
        {
            if (now > action.UndoUntil)
            {
                throw new ApiError(409, "undo_expired", "O prazo para desfazer acabou.");
            }

            await RevertAsync(action, userId, roles, now, cancellationToken);
            (action.UndoneAt, action.UndoneBy) = (now, userId);
            await database.SaveChangesAsync(cancellationToken);
        }

        var body = ReplyBody.Parse(reply.Reply!);
        reply.Reply = (body with { Resolved = Undone }).ToJson();
        await database.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return Message.Of(reply);
    }

    private Task RevertAsync(
        AgentAction action, Guid userId, Role[] roles, DateTimeOffset now, CancellationToken cancellationToken) =>
        action.EntityType switch
        {
            nameof(CareRecord) when action.Tool == AddDelayReasonTool.ToolName =>
                AddDelayReasonTool.UndoAsync(database, action, userId, roles, now, cancellationToken),
            nameof(PatientFact) => UndoFactAsync(action, userId, now, cancellationToken),
            nameof(PlanItem) => AddTaskTool.UndoAsync(database, action, userId, now, cancellationToken),
            nameof(HandoffNote) => AddHandoffNoteTool.UndoAsync(database, action, now, cancellationToken),
            nameof(Account) => UndoAccountAsync(action, userId, now, cancellationToken),
            nameof(ShoppingItem) => UndoSupplyAsync(action, userId, roles, now, cancellationToken),
            _ => RemoveRecordAsync(action, userId, roles, now, cancellationToken),
        };

    /// <summary>
    /// Cada passo volta só se o item ainda está como o assistente o deixou; o prazo é o da ação, já conferido.
    /// </summary>
    private async Task UndoSupplyAsync(
        AgentAction action, Guid userId, Role[] roles, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var item = await ShoppingRules.FindAsync(database, action.PatientId, action.EntityId, cancellationToken);
        var before = ShoppingWriter.Snapshot(item);
        switch (action.Tool)
        {
            case ClaimSupplyTool.ToolName:
                await ShoppingRules.UndoClaimAsync(database, item, userId, now, null, cancellationToken);
                break;
            case CompleteSupplyTool.ToolName:
                await ShoppingRules.UndoCompleteAsync(database, item, userId, now, null, cancellationToken);
                break;
            default:
                if (!await UndoAddAsync(action, item, userId, roles, now, cancellationToken))
                {
                    return;
                }

                break;
        }

        database.AddAudit(
            action.PatientId, userId, "undo", nameof(ShoppingItem), item.Id, now, before,
            ShoppingWriter.Snapshot(item), AuditVia.Assistant);
    }

    /// <summary>Tira o item que o assistente pôs, se ninguém mexeu nele depois.</summary>
    /// <returns>Falso se ele já tinha sido tirado.</returns>
    private Task<bool> UndoAddAsync(
        AgentAction action, ShoppingItem item, Guid userId, Role[] roles, DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        // O que foi juntado a um item que já estava na lista não se separa mais dele.
        if (item.Id != action.Id)
        {
            throw new ApiError(409, "conflict", "O item já estava na lista. Para mudá-lo, use a Reposição.");
        }

        // Assumido ou já chegado: tirar apagaria o que outra pessoa fez.
        return item.Status is ShoppingStatus.Open or ShoppingStatus.Removed
            ? ShoppingRules.RemoveAsync(database, item, userId, roles, now, cancellationToken)
            : throw new ApiError(409, "conflict", "O item já mudou. Para tirá-lo, use a Reposição.");
    }

    private async Task RemoveRecordAsync(
        AgentAction action, Guid userId, Role[] roles, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var record = await RecordQueries.FindAsync(database, action.PatientId, action.EntityId, cancellationToken);
        RecordRules.CheckAuthorWindow(record, userId, roles, now, "undo_expired");
        if (record.DeletedAt is not null)
        {
            return;
        }

        // Apagar levaria junto a correção de outra pessoa.
        if (record.Edits.Any(edit => edit.UserId != userId))
        {
            throw new ApiError(409, "conflict", "Outra pessoa corrigiu este registro. Confira em Tarefas.");
        }

        await PatientAccess.RequireConsentAsync(database, action.PatientId, cancellationToken);
        await RecordWriter.RemoveAsync(database, record, userId, AuditVia.Assistant, now, cancellationToken);
    }

    /// <summary>Apaga o fato e traz de volta o que ele substituiu, se ninguém mexeu depois.</summary>
    private async Task UndoFactAsync(
        AgentAction action, Guid userId, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var fact = await database.PatientFacts.SingleAsync(
            fact => fact.Id == action.EntityId && fact.PatientId == action.PatientId, cancellationToken);
        if (fact.DeletedAt is not null)
        {
            return;
        }

        var written = JsonNode.Parse(action.After!)!["text"]!.GetValue<string>();
        if (fact.ReplacedById is not null || fact.Text != written)
        {
            throw new ApiError(409, "conflict", "Este aprendizado já mudou.");
        }

        fact.DeletedAt = now;
        var old = await database.PatientFacts.SingleOrDefaultAsync(
            old => old.PatientId == action.PatientId && old.ReplacedById == fact.Id, cancellationToken);
        if (old is not null)
        {
            old.ReplacedById = null;
        }

        database.AddAudit(
            action.PatientId, userId, "undo", nameof(PatientFact), fact.Id, now, new { fact.Text },
            via: AuditVia.Assistant);
    }

    private async Task UndoAccountAsync(
        AgentAction action, Guid userId, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var account = await AccountRules.OwnAsync(
            database, userId, action.PatientId, action.EntityId, "undo_expired", now, cancellationToken);
        await RequireUnchangedAsync(action, cancellationToken);
        var change = await RevertAccountAsync(account, action.Tool, now, cancellationToken);
        database.AddAudit(
            action.PatientId, userId, change, nameof(Account), account.Id, now, via: AuditVia.Assistant);
    }

    /// <summary>Desfazer a criação apaga o que houver; o resto, só se nada o contradiz.</summary>
    private async Task RequireUnchangedAsync(AgentAction action, CancellationToken cancellationToken)
    {
        if (action.Tool == SaveAccountTool.ToolName)
        {
            return;
        }

        var others = database.AgentActions.Where(other => other.EntityId == action.EntityId);
        if (await others.AnyAsync(other => other.Seq > action.Seq && other.UndoneAt == null, cancellationToken))
        {
            throw new ApiError(409, "conflict", "O relato mudou depois disso. Desfaça a mudança mais recente.");
        }

        // Quem desfez a criação não quer o relato de volta.
        if (action.Tool == DeleteAccountTool.ToolName && await others.AnyAsync(
            other => other.Tool == SaveAccountTool.ToolName && other.UndoneAt != null, cancellationToken))
        {
            throw new ApiError(409, "conflict", "A anotação deste relato já foi desfeita.");
        }
    }

    /// <returns>O que a auditoria registra.</returns>
    private async Task<string> RevertAccountAsync(
        Account account, string tool, DateTimeOffset now, CancellationToken cancellationToken)
    {
        switch (tool)
        {
            case UpdateAccountTool.ToolName:
                await AccountRules.RevertAsync(database, account, now, cancellationToken);
                return "update";
            case DeleteAccountTool.ToolName:
                await AccountRules.RestoreAsync(database, account, now, cancellationToken);
                return "restore";
            default:
                await AccountRules.DeleteAsync(database, account, now, cancellationToken);
                return "delete";
        }
    }
}
