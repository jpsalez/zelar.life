using Zelar.Api.Data;
using Zelar.Api.Modules.Shopping;

namespace Zelar.Api.Modules.Assistant.Tools;

public class SuppliesTool(ZelarDbContext database, TimeProvider clock) : QueryTool(database, clock)
{
    public override string Name => "get_supplies";

    public override string Description =>
        "A lista de Reposição: o que está faltando em casa, quem vai comprar e o que chegou nos últimos 7 dias.";

    protected override Source Source => new("Reposição", "/reposicao");

    protected override async Task<object> QueryAsync(Query query, CancellationToken cancellationToken)
    {
        var supplies = await ShoppingQueries.ListAsync(Database, query.Patient.Id, query.Now, cancellationToken);
        return new
        {
            items = supplies.Select(supply => new
            {
                supply.Id,
                supply.Title,
                supply.Quantity,
                supply.Notes,
                supply.Urgent,
                supply.Status,
                askedBy = supply.CreatedBy.Name,
                supply.CreatedAt,
                claimedBy = supply.ClaimedBy?.Name,
                doneBy = supply.DoneBy?.Name,
                doneAt = supply.DoneBy?.At,
            }),
        };
    }
}
