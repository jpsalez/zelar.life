namespace Zelar.Api.Modules.Emergency;

public enum EmergencySource
{
    Button,
    Vitals,
    Assistant,
}

public enum EmergencyOutcome
{
    Resolved,
    Mistake,
}

public enum EmergencyAction
{
    Seen,
    Coming,
}

public class Emergency
{
    /// <summary>Vem do aparelho.</summary>
    public required Guid Id { get; init; }
    public required Guid PatientId { get; init; }
    public required Guid TriggeredByUserId { get; init; }
    public required string Reason { get; init; }
    public required EmergencySource Source { get; init; }

    /// <summary>A hora do fato, do aparelho.</summary>
    public required DateTimeOffset StartedAt { get; init; }
    public required DateTimeOffset ReceivedAt { get; init; }
    public required bool CheckClock { get; init; }

    /// <summary>A última vez que o alarme tocou; um disparo juntado o toca de novo.</summary>
    public required DateTimeOffset RangAt { get; set; }
    public DateTimeOffset? EscalatedAt { get; set; }
    public DateTimeOffset? ClosedAt { get; set; }
    public Guid? ClosedByUserId { get; set; }
    public EmergencyOutcome? Outcome { get; set; }

    /// <summary>Disparo juntado à emergência que já estava aberta.</summary>
    public Guid? MergedIntoId { get; set; }
    public List<EmergencyResponse> Responses { get; } = [];
}

public class EmergencyResponse
{
    public required Guid EmergencyId { get; init; }
    public required Guid UserId { get; init; }
    public required EmergencyAction Action { get; set; }
    public required DateTimeOffset At { get; set; }
    public required DateTimeOffset ReceivedAt { get; set; }
}
