namespace Zelar.Api.Common;

public enum AuditVia
{
    Form,
    Assistant,
    System,
}

/// <summary>Adicionada ao mesmo SaveChanges da alteração que descreve.</summary>
public class AuditEntry
{
    public Guid Id { get; init; } = Guid.CreateVersion7();
    public required Guid PatientId { get; init; }
    public Guid? ActorUserId { get; init; }
    public required AuditVia Via { get; init; }
    public required string Action { get; init; }
    public required string EntityType { get; init; }
    public required Guid EntityId { get; init; }
    public string? Before { get; init; }
    public string? After { get; init; }
    public required DateTimeOffset At { get; init; }
}
