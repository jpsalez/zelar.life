namespace Zelar.Api.Modules.Plan;

public enum PlanItemKind
{
    Medication,
    Routine,
}

public enum PlanAction
{
    Created,
    Changed,
    Suspended,
    Reactivated,
    Deleted,
}

public enum PlanItemStatus
{
    Active,
    Suspended,
}

public class PlanItem
{
    public Guid Id { get; init; } = Guid.CreateVersion7();
    public required Guid PatientId { get; init; }
    public required PlanItemKind Kind { get; init; }
    public required DateTimeOffset CreatedAt { get; init; }
    public required Guid CreatedByUserId { get; init; }
    public DateTimeOffset? DeletedAt { get; set; }
    public uint Version { get; set; }
    public List<PlanItemVersion> Versions { get; } = [];
}

/// <summary>Nunca é editada nem apagada: só recebe <see cref="SupersededAt"/>.</summary>
public class PlanItemVersion
{
    public Guid Id { get; init; } = Guid.CreateVersion7();
    public required Guid PlanItemId { get; init; }
    public required int PlanVersion { get; init; }
    public required DateTimeOffset EffectiveFrom { get; init; }
    public DateOnly? AnchorDate { get; init; }
    public required Guid AuthorUserId { get; init; }
    public required DateTimeOffset CreatedAt { get; init; }
    public required PlanAction Action { get; init; }
    public required PlanItemStatus Status { get; init; }
    public string? SuspendedReason { get; init; }

    /// <summary>O item completo desta versão, no formato da API.</summary>
    public required string Data { get; init; }

    /// <summary>A que valia para a vigência escolhida: é o "antes" do Histórico.</summary>
    public Guid? PreviousId { get; init; }
    public DateTimeOffset? SupersededAt { get; set; }
}

public enum CareNoteKind
{
    Restriction,
    Protocol,
}

public class CareNote
{
    public Guid Id { get; init; } = Guid.CreateVersion7();
    public required Guid PatientId { get; init; }
    public required CareNoteKind Kind { get; set; }
    public required string Title { get; set; }
    public required string Text { get; set; }
    public uint Version { get; set; }
}

public enum ContactKind
{
    Family,
    Doctor,
    Emergency,
    HealthPlan,
    Pharmacy,
}

public class Contact
{
    public Guid Id { get; init; } = Guid.CreateVersion7();
    public required Guid PatientId { get; init; }
    public required ContactKind Kind { get; set; }
    public required string Name { get; set; }
    public required string Phone { get; set; }
    public string? Note { get; set; }
    public uint Version { get; set; }
}
