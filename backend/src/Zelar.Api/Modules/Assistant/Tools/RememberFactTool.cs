using System.Text.Json;
using System.Text.Json.Nodes;
using Zelar.Api.Common;
using Zelar.Api.Data;
using Zelar.Api.Modules.Records;

namespace Zelar.Api.Modules.Assistant.Tools;

public class RememberFactTool(ZelarDbContext database, AgentWrites writes) : IAssistantTool
{
    public const string ToolName = "remember_fact";

    public string Name => ToolName;

    public string Description =>
        "Guarda um fato duradouro sobre o paciente (hábito, preferência, medo, o que acalma). Grava na hora; a "
        + "pessoa pode desfazer. Nunca remédio, dose, alergia nem diagnóstico.";

    public IReadOnlyDictionary<string, JsonElement> Parameters { get; } = new Dictionary<string, JsonElement>
    {
        ["text"] = ToolInput.Described("Um fato só, curto, sobre o paciente, sem citar quem contou."),
        ["replacesFactId"] = ToolInput.Described("O id do fato que este corrige; vazio se é novo."),
    };

    public Task<ToolOutcome> ExecuteAsync(ToolCall call, CancellationToken cancellationToken) =>
        writes.SaveAsync(call, Name, (writing, token) => WriteAsync(call, writing, token), cancellationToken);

    private async Task<Change> WriteAsync(ToolCall call, Writing writing, CancellationToken cancellationToken)
    {
        Guid? replaces = call.Optional("replacesFactId") is null ? null : call.Id("replacesFactId");
        var fact = await FactRules.AddAsync(
            database, writing.Patient, call.UserId, writing.Roles, writing.NewId, call.Text("text"),
            AuditVia.Assistant, replaces, writing.Now, cancellationToken);
        var after = new JsonObject { ["text"] = fact.Text };
        if (replaces is not null)
        {
            after["replaces"] = replaces;
        }

        return new("create", nameof(PatientFact), fact.Id, after);
    }
}
