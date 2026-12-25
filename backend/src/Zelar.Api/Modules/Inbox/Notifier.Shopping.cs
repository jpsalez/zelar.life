using Microsoft.EntityFrameworkCore;
using Zelar.Api.Data;
using Zelar.Api.Modules.Shopping;
using Zelar.Api.Modules.Team;

namespace Zelar.Api.Modules.Inbox;

public static partial class Notifier
{
    /// <summary>
    /// Item urgente: na hora, a todos os membros menos quem o pediu ou marcou (contrato 6). Os demais só entram no
    /// resumo do dia.
    /// </summary>
    public static async Task SupplyUrgentAsync(
        ZelarDbContext database, ShoppingItem item, Guid actorId, DateTimeOffset happenedAt, DateTimeOffset now,
        CancellationToken cancellationToken) =>
        await NotifyAsync(
            database,
            new(item.PatientId, InboxKind.SupplyItem, SubjectTypes.Supply, item.Id.ToString(),
                $"supply_item:{item.Id}", "Reposição urgente", item.Title, happenedAt),
            await MembersAsync(
                database, item.PatientId, actorId, cancellationToken, Role.Responsible, Role.Caregiver, Role.Family),
            now, cancellationToken);

    /// <summary>"Chegou" desfeito: o aviso volta para quem não agiu por ele.</summary>
    public static async Task SupplyReopenedAsync(
        ZelarDbContext database, Guid itemId, CancellationToken cancellationToken)
    {
        var items = await Subject(database, SubjectTypes.Supply, [itemId.ToString()], InboxKind.SupplyItem)
            .Where(item => item.Outcome == null)
            .ToListAsync(cancellationToken);
        items.ForEach(item => item.ResolvedAt = null);
    }
}
