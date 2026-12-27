namespace Zelar.Api.Modules.Handoff;

/// <summary>
/// Áudio de "Observações". É do turno, porque a passagem só existe quando ele termina. O arquivo fica no
/// <c>IFileStore</c>; a linha apagada continua.
/// </summary>
public class HandoffAudio
{
    /// <summary>Criado no aparelho.</summary>
    public required Guid Id { get; init; }
    public required Guid PatientId { get; init; }
    public required Guid ShiftId { get; init; }
    public required Guid AuthorUserId { get; init; }
    public required string ContentType { get; init; }
    public required int SizeBytes { get; init; }
    public required int Seconds { get; init; }
    public required string StorageKey { get; init; }

    /// <summary>Gravação, no aparelho.</summary>
    public required DateTimeOffset CreatedAt { get; init; }
    public required DateTimeOffset ReceivedAt { get; init; }
    public DateTimeOffset? DeletedAt { get; set; }
}

/// <summary>Observação de texto do turno.</summary>
public class HandoffNote
{
    public required Guid Id { get; init; }
    public required Guid PatientId { get; init; }
    public required Guid ShiftId { get; init; }
    public required Guid AuthorUserId { get; init; }
    public required string Text { get; init; }
    public required DateTimeOffset CreatedAt { get; init; }
    public DateTimeOffset? DeletedAt { get; set; }
}
