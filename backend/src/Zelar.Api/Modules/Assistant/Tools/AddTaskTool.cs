using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Zelar.Api.Common;
using Zelar.Api.Data;
using Zelar.Api.Modules.Plan;
using Zelar.Api.Modules.Records;
using Zelar.Api.Modules.Team;

namespace Zelar.Api.Modules.Assistant.Tools;

/// <summary>A tarefa de um dia só, que qualquer membro cria, pelas regras da tela.</summary>
public class AddTaskTool(ZelarDbContext database, AgentWrites writes) : IAssistantTool
{
    public const string ToolName = "add_task";

    public string Name => ToolName;

    public string Description =>
        "Cria uma tarefa para um dia só (\"me lembra de dar água às 16h\"). Grava na hora; a pessoa pode desfazer. "
        + "Não vale para remédio nem para o que se repete.";

    public IReadOnlyDictionary<string, JsonElement> Parameters { get; } = new Dictionary<string, JsonElement>
    {
        ["type"] = ToolInput.Schema(ToolInput.OneOf<RoutineType>()),
        ["name"] = ToolInput.Described("O que fazer, curto."),
        ["date"] = ToolInput.Described("AAAA-MM-DD; vazio para hoje."),
        ["time"] = ToolInput.Described("HH:mm."),
        ["note"] = ToolInput.Described("Observação; vazio se não houver."),
    };

    public Task<ToolOutcome> ExecuteAsync(ToolCall call, CancellationToken cancellationToken) =>
        writes.SaveAsync(call, Name, (writing, token) => WriteAsync(call, writing, token), cancellationToken);

    private async Task<Change> WriteAsync(ToolCall call, Writing writing, CancellationToken cancellationToken)
    {
        var type = RecordCareData.Choice<RoutineType>(call.Optional("type")) ?? throw RecordRules.Invalid();
        if (type == RoutineType.Vitals)
        {
            throw RecordRules.Invalid("Tarefa de sinais vitais só se cria na tela.");
        }

        var date = call.Optional("date") is null
            ? PatientTime.ToDate(writing.Now, writing.Patient.TimeZone)
            : call.Day("date");
        var data = PlanRules.Normalize(new RoutineItemData(
            type, call.Text("name"), new FixedTime(call.Text("time")), new Once(date),
            Instructions: call.Optional("note")));
        if (PlanRules.Validate(data) is { Count: > 0 } errors)
        {
            throw RecordRules.Invalid(string.Join(' ', errors.Values.SelectMany(messages => messages)));
        }

        database.Via = AuditVia.Assistant;
        var item = await PlanWriter.CreateAsync(
            database, call.UserId, writing.Patient.Id, PlanItemKind.Routine, data, requested: null,
            confirmAllergy: false, writing.Now, cancellationToken, writing.NewId);
        // O plano já audita.
        return new(null, nameof(PlanItem), item.Id);
    }

    /// <summary>Tira a tarefa, se ninguém a mudou nem registrou nela.</summary>
    public static async Task UndoAsync(
        ZelarDbContext database, AgentAction action, Guid userId, DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        var item = await PlanQueries.ItemAsync(database, action.PatientId, action.EntityId, cancellationToken);
        if (item.DeletedAt is not null)
        {
            return;
        }

        var recorded = await database.CareRecords.AnyAsync(
            record => record.PatientId == action.PatientId && record.PlanItemId == item.Id
                && record.DeletedAt == null,
            cancellationToken);
        if (recorded || item.Versions.Count > 1)
        {
            throw new ApiError(409, "conflict", "A tarefa já mudou ou já tem registro. Confira em Tarefas.");
        }

        database.Via = AuditVia.Assistant;
        await PlanWriter.DeleteAsync(
            database, userId, action.PatientId, PlanItemKind.Routine, item.Id, item.Version, now,
            cancellationToken);
    }
}
