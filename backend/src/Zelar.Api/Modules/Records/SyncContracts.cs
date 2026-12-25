using System.Text.Json;
using System.Text.Json.Serialization;
using Zelar.Api.Modules.Emergency;
using Zelar.Api.Modules.Handoff;
using Zelar.Api.Modules.Plan;
using Zelar.Api.Modules.Shifts;
using Zelar.Api.Modules.Shopping;

namespace Zelar.Api.Modules.Records;

/// <summary>Do item de frontend (spec 15), só o que o servidor usa.</summary>
public record OutboxItem(
    Guid Id, Guid PatientId, string Kind, string Operation, JsonElement Payload, Guid? DependsOn = null);

public record OutboxRequest(DateTimeOffset SentAt, OutboxItem[] Items);

public enum OutboxOutcome
{
    Accepted,
    Duplicate,
    Flagged,
    Rejected,
}

public record OutboxResult(
    Guid Id, OutboxOutcome Outcome,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] RecordFlag[]? Flags = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Code = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Message = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] object? Current = null);

public record OutboxResponse(OutboxResult[] Results);

/// <summary>O que uma correção, um desfazer ou um fim de turno da fila atinge.</summary>
public record OutboxTarget(Guid Id);

// Cursor em DateTime UTC: sai com "Z", e o "+00:00" de um DateTimeOffset viraria espaço na consulta.
public record SyncChanges(
    DateTime Cursor, bool AccessRemoved, CareRecordResponse[] Records, PhotoResponse[] Photos,
    ShiftResponse[] Shifts, HandoffResponse[] Handoffs, SupplyResponse[] Supplies,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] CarePlan? Plan,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] EmergencySheetData? EmergencySheet);
