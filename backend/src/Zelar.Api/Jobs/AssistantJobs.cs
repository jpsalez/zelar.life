using Microsoft.EntityFrameworkCore;
using Zelar.Api.Data;

namespace Zelar.Api.Jobs;

public static class AssistantJobs
{
    /// <summary>
    /// Conversas ficam 12 meses (contrato 9.4). Um segmento não passa de um dia, então nenhum em uso perde o começo.
    /// </summary>
    public static async Task PurgeAsync(
        ZelarDbContext database, DateTimeOffset now, CancellationToken cancellationToken)
    {
        // A proposta vencida não grava mais e leva dado de saúde.
        await database.PendingActions.Where(action => action.ExpiresAt <= now)
            .ExecuteDeleteAsync(cancellationToken);
        var cutoff = now.AddYears(-1);
        await database.AssistantMessages.Where(message => message.CreatedAt < cutoff)
            .ExecuteDeleteAsync(cancellationToken);
        await database.AssistantTurns.Where(turn => turn.StartedAt < cutoff)
            .ExecuteDeleteAsync(cancellationToken);
        await database.Conversations
            .Where(conversation => conversation.CreatedAt < cutoff
                && !database.AssistantMessages.Any(message => message.ConversationId == conversation.Id)
                && !database.AssistantTurns.Any(turn => turn.ConversationId == conversation.Id))
            .ExecuteDeleteAsync(cancellationToken);
    }
}
