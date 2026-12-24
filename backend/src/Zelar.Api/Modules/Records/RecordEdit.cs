namespace Zelar.Api.Modules.Records;

/// <summary>Uma correção, com o que o registro dizia antes dela.</summary>
public class RecordEdit
{
    public Guid Id { get; init; } = Guid.CreateVersion7();
    public required Guid RecordId { get; init; }
    public required Guid UserId { get; init; }

    /// <summary>Lançamento da correção, no aparelho.</summary>
    public required DateTimeOffset At { get; init; }
    public required DateTimeOffset ReceivedAt { get; init; }
    public required string Reason { get; init; }
    public required string Before { get; init; }
}
