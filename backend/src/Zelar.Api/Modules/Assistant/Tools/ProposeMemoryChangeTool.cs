using System.Text.Json;
using Zelar.Api.Common;
using Zelar.Api.Data;
using Zelar.Api.Modules.Records;

namespace Zelar.Api.Modules.Assistant.Tools;

public record MemoryCommand(string Text, uint Version);

public class ProposeMemoryChangeTool(ZelarDbContext database, Proposer proposer)
    : ProposalTool<MemoryCommand>(proposer)
{
    public override string Name => "propose_memory_change";

    public override string Description =>
        "Propõe mudar o \"Jeito dela\", o que o assistente guarda sobre os gostos e costumes do paciente.";

    public override IReadOnlyDictionary<string, JsonElement> Parameters { get; } = new Dictionary<string, JsonElement>
    {
        ["newText"] = ToolInput.Described(
            "O texto inteiro como deve ficar, mantendo o que continua valendo; vazio apaga."),
    };

    public override Permission PermissionFor(ToolCall call) => Permission.Edit;

    protected override async Task<MemoryCommand> ReadAsync(
        ToolCall call, ProposalContext context, CancellationToken cancellationToken)
    {
        var text = call.Text("newText").Trim();
        RecordRules.CheckLength(text, MemoryRules.MaxLength);
        var current = await MemoryRules.ReadAsync(database, context.Patient.Id, cancellationToken);
        return new(text, current.Version);
    }

    protected override async Task<ReplyBody> PreviewAsync(
        MemoryCommand command, ProposalContext context, CancellationToken cancellationToken)
    {
        var current = await MemoryRules.ReadAsync(database, context.Patient.Id, cancellationToken);
        return command.Text == current.Text
            ? throw RecordRules.Invalid("O texto já é esse.")
            : Confirmation(
                "Mudar o \"Jeito dela\"", current.Text is "" ? "Nada guardado" : current.Text,
                command.Text is "" ? "Apagado" : command.Text);
    }

    protected override async Task<Applied> ApplyAsync(
        MemoryCommand command, ProposalContext context, CancellationToken cancellationToken)
    {
        await MemoryRules.SaveAsync(
            database, context.UserId, context.Patient.Id, new(command.Text, command.Version), context.Now,
            cancellationToken);
        return new(nameof(PatientMemory), context.Patient.Id);
    }
}
