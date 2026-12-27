using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Zelar.Api.Common;
using Zelar.Api.Data;
using Zelar.Api.Modules.Handoff;
using Zelar.Api.Modules.Records;
using Zelar.Api.Modules.Shifts;

namespace Zelar.Api.Modules.Assistant.Tools;

/// <summary>Uma observação de texto na passagem do turno em andamento, com o cartão e o desfazer dela.</summary>
public class AddHandoffNoteTool(ZelarDbContext database, AgentWrites writes) : IAssistantTool
{
    public const string ToolName = "add_handoff_note";

    public string Name => ToolName;

    public string Description =>
        "Guarda uma observação para a passagem do turno em andamento de quem fala. Grava na hora; ela pode desfazer.";

    public IReadOnlyDictionary<string, JsonElement> Parameters { get; } = new Dictionary<string, JsonElement>
    {
        ["text"] = ToolInput.Described("A observação, com as palavras da pessoa."),
    };

    public Task<ToolOutcome> ExecuteAsync(ToolCall call, CancellationToken cancellationToken) =>
        writes.SaveAsync(call, Name, (writing, token) => WriteAsync(call, writing, token), cancellationToken);

    private async Task<Change> WriteAsync(ToolCall call, Writing writing, CancellationToken cancellationToken)
    {
        var shift = await database.Shifts.Active().SingleOrDefaultAsync(
            shift => shift.PatientId == writing.Patient.Id && shift.UserId == call.UserId, cancellationToken)
            ?? throw new ApiError(409, "shift_not_active", "Você não está em um turno.");
        database.Via = AuditVia.Assistant;
        var note = await HandoffNoteRules.AddAsync(
            database, shift, call.Text("text"), writing.NewId, writing.Now, cancellationToken);
        // A regra já audita.
        return new(null, nameof(HandoffNote), note.Id);
    }

    public static async Task<Saved> CardAsync(
        ZelarDbContext database, AgentAction action, CancellationToken cancellationToken)
    {
        var note = (await database.HandoffNotes.FindAsync([action.EntityId], cancellationToken))!;
        return new("handoffNote", "Observação na passagem", note.Text);
    }

    /// <summary>Só enquanto o turno está em andamento: depois, ela já foi entregue.</summary>
    public static async Task UndoAsync(
        ZelarDbContext database, AgentAction action, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var note = await database.HandoffNotes.SingleAsync(
            note => note.Id == action.EntityId && note.PatientId == action.PatientId, cancellationToken);
        var shift = await database.Shifts.SingleAsync(shift => shift.Id == note.ShiftId, cancellationToken);
        database.Via = AuditVia.Assistant;
        HandoffNoteRules.Delete(database, shift, note, now);
    }
}
