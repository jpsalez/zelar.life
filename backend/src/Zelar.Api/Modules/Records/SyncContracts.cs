using System.Text.Json;
using System.Text.Json.Serialization;
using Zelar.Api.Modules.Plan;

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
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Message = null);

public record OutboxResponse(OutboxResult[] Results);

/// <summary>O registro que uma correção ou um desfazer da fila atinge.</summary>
public record RecordTarget(Guid Id);

// Cursor em DateTime UTC: sai com "Z", e o "+00:00" de um DateTimeOffset viraria espaço na consulta.
public record SyncChanges(
    DateTime Cursor, bool AccessRemoved, CareRecordResponse[] Records, PhotoResponse[] Photos,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] CarePlan? Plan);
