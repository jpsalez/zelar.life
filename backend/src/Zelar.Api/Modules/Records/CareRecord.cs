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
    public required RecordStatus Status { get; set; }
    public string? Reason { get; set; }
    public string? Note { get; set; }
    public required string Data { get; set; }

    /// <summary>Hora do fato, no aparelho.</summary>
    public required DateTimeOffset At { get; set; }

    /// <summary>Hora do lançamento, no aparelho.</summary>
    public required DateTimeOffset CreatedAt { get; init; }
    public required DateTimeOffset ReceivedAt { get; init; }

    /// <summary>Última mudança no servidor, inclusive de marcas: é o que a sincronização busca.</summary>
    public required DateTimeOffset UpdatedAt { get; set; }
    public int? PlanVersion { get; init; }
    public required AuditVia Via { get; init; }
    public bool OffShift { get; init; }
    public bool ByFamily { get; init; }
    public string? OverLimitReason { get; set; }
    public RecordFlag[] Flags { get; set; } = [];

    /// <summary>Segundo registro ativo da mesma dose.</summary>
    public bool IsDuplicate { get; set; }
    public DateTimeOffset? DeletedAt { get; set; }
    public Guid? DeletedByUserId { get; set; }
    public uint Version { get; set; }
    public List<RecordEdit> Edits { get; } = [];
}
