namespace Zelar.Api.Modules.Shifts;

public enum ShiftRequestStatus
{
    Pending,
    Accepted,
    Declined,
    Canceled,
    Expired,
}

/// <summary>"Me prontifico": não cobre o horário até o responsável aprovar (contrato 5.7).</summary>
public class ShiftRequest
{
    /// <summary>Vem do aparelho.</summary>
    public required Guid Id { get; init; }
    public required Guid PatientId { get; init; }
    public required Guid UserId { get; init; }
    public required DateTimeOffset Start { get; init; }
    public required DateTimeOffset End { get; init; }
    public ShiftRequestStatus Status { get; set; }

    /// <summary>O recado de quem aprovou ou recusou.</summary>
    public string? Note { get; set; }
    public required DateTimeOffset CreatedAt { get; init; }
    public required DateTimeOffset ExpiresAt { get; init; }
    public Guid? DecidedByUserId { get; set; }
    public DateTimeOffset? DecidedAt { get; set; }
    public Guid? ShiftId { get; set; }
    public uint Version { get; set; }
}
