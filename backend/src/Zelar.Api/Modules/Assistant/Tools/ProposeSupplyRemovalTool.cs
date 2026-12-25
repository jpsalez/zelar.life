using System.Text.Json;
using Zelar.Api.Common;
using Zelar.Api.Data;
using Zelar.Api.Modules.Shopping;

namespace Zelar.Api.Modules.Assistant.Tools;

public record SupplyRemoval(Guid ItemId);

/// <summary>Quem não pediu o item nem é responsável recebe a recusa da regra, e o cartão vira sugestão.</summary>
public class ProposeSupplyRemovalTool(ZelarDbContext database, Proposer proposer)
    : ProposalTool<SupplyRemoval>(proposer)
{
    public override string Name => "propose_supply_removal";

    public override string Description =>
        "Propõe tirar um item da lista de Reposição, sem que ele tenha chegado. Só quem pediu o item ou o responsável "
        + "confirma.";

    public override IReadOnlyDictionary<string, JsonElement> Parameters { get; } = new Dictionary<string, JsonElement>
    {
        ["itemId"] = ToolInput.Described("O id do item, de get_supplies."),
    };

    public override Permission PermissionFor(ToolCall call) => Permission.View;

    protected override Task<SupplyRemoval> ReadAsync(
        ToolCall call, ProposalContext context, CancellationToken cancellationToken) =>
        Task.FromResult(new SupplyRemoval(call.Id("itemId")));

    protected override async Task<ReplyBody> PreviewAsync(
        SupplyRemoval command, ProposalContext context, CancellationToken cancellationToken)
    {
        var item = await ShoppingRules.FindAsync(database, context.Patient.Id, command.ItemId, cancellationToken);
        if (!item.IsListed)
        {
            throw new ApiError(409, "item_closed", "Este item não está mais na lista.");
        }

        var supply = await ShoppingQueries.ResponseAsync(database, item, cancellationToken);
        string?[] parts =
        [
            supply.Title, supply.Quantity, supply.Urgent ? "urgente" : null,
            supply.ClaimedBy is { } claim ? $"{claim.Name} vai comprar" : null,
        ];
        return Confirmation("Remover da Reposição", string.Join(" · ", parts.OfType<string>()), "Fora da lista");
    }

    protected override async Task<Applied> ApplyAsync(
        SupplyRemoval command, ProposalContext context, CancellationToken cancellationToken)
    {
        var (supply, _) = await ShoppingWriter.RemoveAsync(
            database, context.UserId, context.Patient.Id, command.ItemId, context.Now, cancellationToken);
        return new(nameof(ShoppingItem), supply.Id);
    }
}
