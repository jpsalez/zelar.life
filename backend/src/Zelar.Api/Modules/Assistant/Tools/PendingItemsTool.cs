using Zelar.Api.Data;
using Zelar.Api.Modules.Inbox;

namespace Zelar.Api.Modules.Assistant.Tools;

public class PendingItemsTool(ZelarDbContext database, TimeProvider clock) : QueryTool(database, clock)
{
    private const int MaxItems = 30;

    public override string Name => "get_pending_items";

    public override string Description => "O que está esperando uma ação de quem fala, na Caixa de entrada.";

    protected override Source Source => new("Caixa de entrada", "/caixa-de-entrada");

    protected override async Task<object> QueryAsync(Query query, CancellationToken cancellationToken)
    {
        var items = await InboxQueries.ListAsync(
            Database, query.Call.UserId, "pending", query.Patient.Id, query.Now, cancellationToken);
        return new
        {
            items = items.Take(MaxItems)
                .Select(item => new
                {
                    item.Title,
                    item.Detail,
                    item.HappenedAt,
                    item.Count,
                    questionId = item.Kind == InboxKind.Question ? item.SubjectId : null,
                }),
            omitted = Math.Max(0, items.Length - MaxItems),
        };
    }
}
