using Microsoft.EntityFrameworkCore;
using Zelar.Api.Data;

namespace Zelar.Api.Modules.Assistant;

public static class AssistantQueries
{
    private const int PageSize = 50;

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

    private static IQueryable<AssistantMessage> VisibleTo(ZelarDbContext database, Guid patientId, Guid userId) =>
        from message in database.AssistantMessages.AsNoTracking()
        join conversation in database.Conversations on message.ConversationId equals conversation.Id
        where conversation.PatientId == patientId && conversation.UserId == userId && message.Reply != null
        select message;
}
