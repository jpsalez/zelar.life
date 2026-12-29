using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using Zelar.Api.Common;
using Zelar.Api.Modules.Patients;

namespace Zelar.Api.Modules.Records;

public record RecordAuthor(string Name, AuditVia Via);

public record RecordDraft(
    Guid Id, RecordStatus Status, DateTimeOffset At, DateTimeOffset CreatedAt, RecordData Data, string? TaskId = null,
    string? Reason = null, string? Note = null, int? PlanVersion = null, string? OverLimitReason = null,
    bool ConfirmDuplicate = false, bool ConfirmMedication = false);

public record RecordChange(
    RecordStatus Status, DateTimeOffset At, DateTimeOffset CreatedAt, RecordData Data, uint Version,
    string? CorrectionReason = null, string? Reason = null, string? Note = null);

public record UndoRequest(DateTimeOffset CreatedAt);

/// <summary>De onde veio o lançamento: a fila do aparelho tem regras próprias (contrato 10).</summary>
public record RecordOrigin(DateTimeOffset? DeviceTime, bool FromOutbox, AuditVia Via = AuditVia.Form);

/// <summary>O que a resposta de um registro junta de fora dele; as fotos, só as que quem pede pode ver.</summary>
public record RecordContext(IReadOnlyDictionary<Guid, string> Names, ILookup<Guid, Guid> PhotoIds);

public record RecordCorrection(string Name, DateTimeOffset At, string Reason, JsonNode Before);

/// <summary>Um registro do dia fora das tarefas: avulso ou "se necessário".</summary>
/// <param name="TaskTitle">Falta no avulso que não é remédio.</param>
public record ExtraRecord(
    CareRecordResponse Record,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? TaskTitle);

public record CareRecordResponse(
    Guid Id, Guid PatientId,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? TaskId,
    RecordStatus Status,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Reason,
    DateTimeOffset At, DateTimeOffset CreatedAt, DateTimeOffset ReceivedAt,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] int? PlanVersion,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Note,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? OverLimitReason,
    RecordAuthor By, bool OffShift, bool ByFamily, RecordFlag[] Flags,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] DateTimeOffset? DeletedAt,
    JsonNode Data, uint Version, RecordCorrection[] Corrections, Guid[] PhotoIds)
{
    public static CareRecordResponse From(CareRecord record, RecordContext context) => new(
        record.Id, record.PatientId,
        record is { PlanItemId: { } itemId, ScheduledDate: { } date }
            ? TaskIdOf(itemId, date, record.ScheduledTime)
            : null,
        record.Status, record.Reason, record.At, record.CreatedAt, record.ReceivedAt, record.PlanVersion, record.Note,
        record.OverLimitReason, new(context.Names[record.AuthorUserId], record.Via), record.OffShift, record.ByFamily,
        record.Flags,
        record.DeletedAt, JsonNode.Parse(record.Data)!, record.Version,
        [
            .. record.Edits.OrderBy(edit => edit.ReceivedAt).Select(edit => new RecordCorrection(
                context.Names[edit.UserId], edit.At, edit.Reason, JsonNode.Parse(edit.Before)!)),
        ],
        record.DeletedAt is null ? [.. context.PhotoIds[record.Id]] : []);

    /// <summary>O aparelho sem internet monta o mesmo texto.</summary>
    public static string TaskIdOf(Guid planItemId, DateOnly date, TimeOnly? time) => time is null
        ? $"{planItemId}|{date:yyyy-MM-dd}"
        : $"{planItemId}|{date:yyyy-MM-dd}|{TimeText.Format(time)}";
}

/// <summary>A exportação leva também o que a tela não recebe.</summary>
public record ExportedCareRecord(
    CareRecordResponse Record, string Title, RecordType Type, bool IsDuplicate,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? DeletedBy);

public record PhotoResponse(
    Guid Id, Guid RecordId, string ContentType, int SizeBytes, DateTimeOffset CreatedAt,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] DateTimeOffset? DeletedAt)
{
    public static PhotoResponse From(Photo photo) => new(
        photo.Id, photo.RecordId, photo.ContentType, photo.SizeBytes, photo.CreatedAt, photo.DeletedAt);
}

public record ExportedPhoto(PhotoResponse Photo, string UploadedBy);

public enum TaskKind
{
    Medication,
    Routine,
    [JsonStringEnumMemberName("asNeeded")]
    AsNeeded,
}

public record AsNeededState(
    int TakenLast24h, int MaxPerDay, double MinIntervalHours,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] DateTimeOffset? AvailableFrom);

/// <summary>Uma dose ou ocorrência do dia. "Se necessário" não tem hora.</summary>
public record CareTask(
    string Id, TaskKind Kind, RecordType RecordType, string Title,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Note,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Time,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? WindowEnd,
    int LateToleranceMinutes, bool ProfessionalOnly, int PlanVersion, string Status, bool Late,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] CareRecordResponse? Record,
    CareRecordResponse[] OtherRecords,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] AsNeededState? AsNeeded);

/// <summary>Um lado nulo não tem limite.</summary>
public record VitalsRange(
    double[] Normal,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] double?[]? Critical);
