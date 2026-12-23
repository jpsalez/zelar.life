using System.Text.Json.Serialization;
using Zelar.Api.Common;

namespace Zelar.Api.Modules.Records;

public enum RecordType
{
    Medication,
    Meal,
    Bath,
    Vitals,
    Exercise,
    Sleep,
    Incident,
    Mood,
    Hygiene,
    Hydration,
    Repositioning,
    Diaper,
    Walk,
    Other,
}

public enum RecordStatus
{
    Done,
    Partial,
    [JsonStringEnumMemberName("notDone")]
    NotDone,
    [JsonStringEnumMemberName("notObserved")]
    NotObserved,
}

public enum RecordFlag
{
    [JsonStringEnumMemberName("possibleDoubleDose")]
    PossibleDoubleDose,
    [JsonStringEnumMemberName("planChanged")]
    PlanChanged,
    [JsonStringEnumMemberName("overLimit")]
    OverLimit,
    [JsonStringEnumMemberName("checkTime")]
    CheckTime,
}

public class CareRecord
{
    /// <summary>Criado no aparelho.</summary>
    public required Guid Id { get; init; }
    public required Guid PatientId { get; init; }
    public required Guid AuthorUserId { get; init; }
    public Guid? PlanItemId { get; init; }

    /// <summary>Data local da dose ou ocorrência; a hora falta em "se necessário" e no avulso.</summary>
    public DateOnly? ScheduledDate { get; init; }
    public TimeOnly? ScheduledTime { get; init; }
    public required RecordType Type { get; init; }

    /// <summary>Cópia do título do plano na versão usada.</summary>
    public required string Title { get; init; }
    public required RecordStatus Status { get; init; }
    public string? Reason { get; init; }
    public string? Note { get; init; }
    public required string Data { get; init; }

    /// <summary>Hora do fato, no aparelho.</summary>
    public required DateTimeOffset At { get; init; }

    /// <summary>Hora do lançamento, no aparelho.</summary>
    public required DateTimeOffset CreatedAt { get; init; }
    public required DateTimeOffset ReceivedAt { get; init; }
    public int? PlanVersion { get; init; }
    public required AuditVia Via { get; init; }
    public bool OffShift { get; init; }
    public bool ByFamily { get; init; }
    public string? OverLimitReason { get; init; }
    public RecordFlag[] Flags { get; init; } = [];

    /// <summary>Segundo registro ativo da mesma dose.</summary>
    public bool IsDuplicate { get; init; }
    public DateTimeOffset? DeletedAt { get; set; }
    public Guid? DeletedByUserId { get; init; }
    public uint Version { get; set; }
}
