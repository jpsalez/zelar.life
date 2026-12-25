using System.Text.Json;
using Zelar.Api.Common;
using Zelar.Api.Data;
using Zelar.Api.Modules.Shopping;

namespace Zelar.Api.Modules.Assistant.Tools;

public class AddSupplyTool(ZelarDbContext database, AgentWrites writes) : IAssistantTool
{
    public string Name => "add_supply";

    public string Description =>
        "Põe na Reposição um item que a pessoa disse estar faltando ou acabando em casa. Grava na hora; ela pode "
        + "desfazer. Não compra nem encomenda nada.";

    public IReadOnlyDictionary<string, JsonElement> Parameters { get; } = new Dictionary<string, JsonElement>
    {
        ["title"] = ToolInput.Described("O que está faltando, como a pessoa disse."),
        ["quantity"] = ToolInput.Described("Quanto comprar, se a pessoa disse; vazio se não."),
        ["notes"] = ToolInput.Described("Observação dita pela pessoa; vazio se não houve."),
        ["urgent"] = ToolInput.Schema(new { type = "boolean", description = "Só se a pessoa disse que é urgente." }),
    };

    public Task<ToolOutcome> ExecuteAsync(ToolCall call, CancellationToken cancellationToken) =>
        writes.SaveAsync(
            call, Name,
            async (writing, token) =>
            {
                var draft = new SupplyDraft(
                    writing.NewId, call.Text("title"), call.Optional("quantity"), call.Optional("notes"),
                    call.Flag("urgent"));
                var (item, action, before) = await ShoppingRules.AddAsync(
                    database, call.UserId, call.PatientId, draft, AuditVia.Assistant, writing.Now, token);
                return action is null
                    ? throw new ApiError(409, "item_already_listed", $"{item.Title} já está na Reposição.")
                    : ShoppingWriter.ChangeOf(action, item, before);
            },
            cancellationToken);
}
