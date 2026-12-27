using System.Text.Json;
using System.Text.Json.Nodes;
using Zelar.Api.Common;
using Zelar.Api.Data;
using Zelar.Api.Modules.Records;
using Zelar.Api.Modules.Team;

namespace Zelar.Api.Modules.Assistant.Tools;

/// <summary>O motivo do atraso de um registro já feito, contado depois.</summary>
public class AddDelayReasonTool(ZelarDbContext database, AgentWrites writes) : IAssistantTool
{
    public const string ToolName = "add_delay_reason";

    public string Name => ToolName;

    public string Description =>
        "Guarda o motivo do atraso num registro já feito e ainda sem motivo. Grava na hora; a pessoa pode desfazer.";

    public IReadOnlyDictionary<string, JsonElement> Parameters { get; } = new Dictionary<string, JsonElement>
    {
        ["recordId"] = ToolInput.Described("O id do registro, devolvido por record_care ou get_day_tasks."),
        ["reason"] = ToolInput.Described("O motivo, com as palavras da pessoa."),
    };

    public Task<ToolOutcome> ExecuteAsync(ToolCall call, CancellationToken cancellationToken) =>
        writes.SaveAsync(call, Name, (writing, token) => WriteAsync(call, writing, token), cancellationToken);

    private async Task<Change> WriteAsync(ToolCall call, Writing writing, CancellationToken cancellationToken)
    {
        await PatientAccess.RequireConsentAsync(database, writing.Patient.Id, cancellationToken);
        var record = await RecordQueries.FindAsync(
            database, writing.Patient.Id, call.Id("recordId"), cancellationToken);
        if (record.DeletedAt is not null)
        {
            throw ApiError.NotFound();
        }

        RecordRules.CheckAuthorWindow(
            record, call.UserId, writing.Roles, writing.Now, "correction_window_closed");
        if (record.Status != RecordStatus.Done || record.Reason is not null)
        {
            throw RecordRules.Invalid("Só dá para anotar o motivo num registro feito e ainda sem motivo.");
        }

        var reason = call.Optional("reason") ?? throw RecordRules.Invalid("Pergunte à pessoa o motivo.");
        RecordRules.CheckLength(reason);
        record.Reason = reason;
        record.UpdatedAt = writing.Now;
        return new(
            "update", nameof(CareRecord), record.Id, new JsonObject { ["reason"] = reason },
            new JsonObject { ["reason"] = null });
    }

    /// <summary>Tira só o motivo; o registro fica.</summary>
    public static async Task UndoAsync(
        ZelarDbContext database, AgentAction action, Guid userId, Role[] roles, DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        var record = await RecordQueries.FindAsync(database, action.PatientId, action.EntityId, cancellationToken);
        RecordRules.CheckAuthorWindow(record, userId, roles, now, "undo_expired");
        if (record.DeletedAt is not null || record.Reason is null)
        {
            return;
        }

        if (record.Reason != JsonNode.Parse(action.After!)!["reason"]!.GetValue<string>())
        {
            throw new ApiError(409, "conflict", "O motivo já mudou. Confira em Tarefas.");
        }

        await PatientAccess.RequireConsentAsync(database, action.PatientId, cancellationToken);
        database.AddAudit(
            action.PatientId, userId, "undo", nameof(CareRecord), record.Id, now, new { record.Reason },
            via: AuditVia.Assistant);
        record.Reason = null;
        record.UpdatedAt = now;
    }
}
