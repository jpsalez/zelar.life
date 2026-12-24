using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using Zelar.Api.Common;
using Zelar.Api.Data;

namespace Zelar.Api.Modules.Assistant;

public static class AssistantQueries
{
    public const int PageSize = 50;

    /// <summary>As mais recentes antes do cursor, em ordem de conversa.</summary>
    public static async Task<MessagePage> PageAsync(
        ZelarDbContext database, Guid patientId, Guid userId, long? before, int? limit,
        CancellationToken cancellationToken)
    {
        var size = Math.Clamp(limit ?? PageSize, 1, PageSize);
        var messages = await VisibleTo(database, patientId, userId)
            .Where(message => before == null || message.Seq < before)
            .OrderByDescending(message => message.Seq)
            .Take(size + 1)
            .ToListAsync(cancellationToken);
        var next = messages.Count > size ? messages[size - 1].Seq.ToString() : null;
        return new([.. messages.Take(size).Reverse().Select(Message.Of)], next);
    }

    /// <summary>Só a de quem exporta: a conversa de outra pessoa não é mostrada nem ao responsável.</summary>
    public static async Task<Message[]> ExportAsync(
        ZelarDbContext database, Guid patientId, Guid userId, CancellationToken cancellationToken)
    {
        var messages = await VisibleTo(database, patientId, userId)
            .OrderBy(message => message.Seq)
            .ToListAsync(cancellationToken);
        return [.. messages.Select(Message.Of)];
    }

    /// <summary>Da mais nova para a mais antiga; sem limite, todas.</summary>
    public static async Task<AgentActionResponse[]> ActionsAsync(
        ZelarDbContext database, Guid patientId, long? before, int? limit, CancellationToken cancellationToken)
    {
        var query =
            from action in database.AgentActions.AsNoTracking()
            where action.PatientId == patientId && (before == null || action.Seq < before)
            join user in database.Users on action.UserId equals user.Id
            orderby action.Seq descending
            select new { action, user.Name };
        var rows = await (limit is { } count ? query.Take(count) : query).ToListAsync(cancellationToken);
        return [.. rows.Select(row => AgentActionResponse.From(row.action, row.Name))];
    }

    /// <summary>Uma resposta da própria conversa; a de outra pessoa não existe para quem pede.</summary>
    public static async Task<AssistantMessage> ReplyAsync(
        ZelarDbContext database, Guid patientId, Guid userId, Guid messageId, CancellationToken cancellationToken) =>
        await (
            from message in database.AssistantMessages
            join conversation in database.Conversations on message.ConversationId equals conversation.Id
            where message.Id == messageId && message.Reply != null
                && conversation.PatientId == patientId && conversation.UserId == userId
            select message).SingleOrDefaultAsync(cancellationToken)
        ?? throw ApiError.NotFound();

    public static async Task<ExportedProposal[]> ExportProposalsAsync(
        ZelarDbContext database, Guid patientId, Guid userId, CancellationToken cancellationToken)
    {
        var pending = await database.PendingActions.AsNoTracking()
            .Where(action => action.PatientId == patientId && action.UserId == userId)
            .OrderBy(action => action.ExpiresAt)
            .ToListAsync(cancellationToken);
        return [.. pending.Select(action => new ExportedProposal(
            action.Tool, JsonNode.Parse(action.Command)!, action.ExpiresAt))];
    }

    /// <summary>O desfecho das últimas propostas, que acontece fora da conversa do modelo.</summary>
    public static async Task<ProposalOutcome[]> ProposalsAsync(
        ZelarDbContext database, Guid conversationId, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var since = now.AddDays(-2);
        var replies = await database.AssistantMessages.AsNoTracking()
            .Where(message => message.ConversationId == conversationId && message.Reply != null
                && message.Content != null && message.CreatedAt > since)
            .OrderByDescending(message => message.Seq)
            .ToListAsync(cancellationToken);
        return
        [
            .. replies
                .Select(message => (Message: message, Card: ReplyBody.Parse(message.Reply!)))
                .Where(reply => reply.Card.Kind is ReplyKind.Confirm or ReplyKind.Rewrite)
                .Take(6)
                .Reverse()
                .Select(reply => new ProposalOutcome(
                    reply.Message.ReplyToId!.Value, reply.Card.Tool, reply.Card.Resolved switch
                    {
                        null when reply.Message.CreatedAt + Proposer.Lifetime <= now => "vencida",
                        null => "pendente",
                        "cancelled" => "cancelada",
                        _ => "confirmada",
                    })),
        ];
    }

    private static IQueryable<AssistantMessage> VisibleTo(ZelarDbContext database, Guid patientId, Guid userId) =>
        from message in database.AssistantMessages.AsNoTracking()
        join conversation in database.Conversations on message.ConversationId equals conversation.Id
        where conversation.PatientId == patientId && conversation.UserId == userId && message.Reply != null
        select message;
}
