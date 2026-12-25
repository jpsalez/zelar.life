using System.Text.Json;
using Zelar.Api.Common;
using Zelar.Api.Data;
using Zelar.Api.Modules.Shopping;

namespace Zelar.Api.Modules.Assistant.Tools;

/// <summary>"Eu compro" e "Chegou" pelo assistente: um passo de um item que já está na lista.</summary>
public abstract class SupplyStepTool(ZelarDbContext database, AgentWrites writes) : IAssistantTool
{
    public abstract string Name { get; }
    public abstract string Description { get; }

    public IReadOnlyDictionary<string, JsonElement> Parameters { get; } = new Dictionary<string, JsonElement>
    {
        ["itemId"] = ToolInput.Described("O id do item, de get_supplies."),
    };

    protected ZelarDbContext Database => database;

    public Task<ToolOutcome> ExecuteAsync(ToolCall call, CancellationToken cancellationToken) =>
        writes.SaveAsync(
            call, Name,
            async (writing, token) =>
            {
                var item = await ShoppingRules.FindAsync(database, call.PatientId, call.Id("itemId"), token);
                var before = ShoppingWriter.Snapshot(item);
                return await StepAsync(item, call.UserId, writing.Now, token)
                    ? ShoppingWriter.ChangeOf(AuditAction, item, before)
                    : throw new ApiError(409, "conflict", "O item já estava assim. Nada mudou.");
            },
            cancellationToken);

    protected abstract string AuditAction { get; }

    protected abstract Task<bool> StepAsync(
        ShoppingItem item, Guid userId, DateTimeOffset now, CancellationToken cancellationToken);
}

public class ClaimSupplyTool(ZelarDbContext database, AgentWrites writes) : SupplyStepTool(database, writes)
{
    public const string ToolName = "claim_supply";

    public override string Name => ToolName;

    public override string Description =>
        "Marca que quem fala vai comprar um item da Reposição (\"eu compro\"). Grava na hora; a pessoa pode desfazer.";

    protected override string AuditAction => "claim";

    protected override Task<bool> StepAsync(
        ShoppingItem item, Guid userId, DateTimeOffset now, CancellationToken cancellationToken) =>
        ShoppingRules.ClaimAsync(Database, item, userId, now, cancellationToken);
}

public class CompleteSupplyTool(ZelarDbContext database, AgentWrites writes) : SupplyStepTool(database, writes)
{
    public const string ToolName = "complete_supply";

    public override string Name => ToolName;

    public override string Description =>
        "Marca que um item da Reposição chegou em casa, quando a pessoa contou que chegou. Grava na hora; ela pode "
        + "desfazer.";

    protected override string AuditAction => "complete";

    protected override Task<bool> StepAsync(
        ShoppingItem item, Guid userId, DateTimeOffset now, CancellationToken cancellationToken) =>
        ShoppingRules.CompleteAsync(Database, item, userId, now, now, cancellationToken);
}
