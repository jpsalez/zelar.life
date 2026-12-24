using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Zelar.Api.Common;
using Zelar.Api.Data;
using Zelar.Api.Modules.Assistant.Tools;
using Zelar.Api.Modules.Records;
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
        var reply = await ReplyAsync(patientId, userId, messageId, cancellationToken);
        var actions = await database.AgentActions
            .Where(action => action.MessageId == reply.ReplyToId && action.UserId == userId)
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

        var body = JsonSerializer.Deserialize<ReplyBody>(reply.Reply!, ApiJson.Options)!;
        reply.Reply = (body with { Resolved = Undone }).ToJson();
        await database.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return Message.Of(reply);
    }

    private async Task<AssistantMessage> ReplyAsync(
        Guid patientId, Guid userId, Guid messageId, CancellationToken cancellationToken) =>
        await (
            from message in database.AssistantMessages
            join conversation in database.Conversations on message.ConversationId equals conversation.Id
            where message.Id == messageId && message.Reply != null
                && conversation.PatientId == patientId && conversation.UserId == userId
            select message).SingleOrDefaultAsync(cancellationToken)
        ?? throw ApiError.NotFound();

    private Task RevertAsync(
        AgentAction action, Guid userId, Role[] roles, DateTimeOffset now, CancellationToken cancellationToken) =>
        action.EntityType == nameof(Account)
            ? UndoAccountAsync(action, userId, now, cancellationToken)
            : RemoveRecordAsync(action, userId, roles, now, cancellationToken);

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
                AccountRules.Revert(account, now);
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
