namespace Zelar.Api.Modules.Records;

/// <summary>O arquivo fica no <c>IFileStore</c>; a linha apagada continua, para o aparelho saber.</summary>
public class Photo
{
    /// <summary>Criado no aparelho.</summary>
    public required Guid Id { get; init; }
    public required Guid PatientId { get; init; }
    public required Guid RecordId { get; init; }
    public required Guid UploadedByUserId { get; init; }
    public required string ContentType { get; init; }
    public required int SizeBytes { get; init; }
    public required string StorageKey { get; init; }

    /// <summary>Lançamento, no aparelho.</summary>
    public required DateTimeOffset CreatedAt { get; init; }
    public required DateTimeOffset ReceivedAt { get; init; }
    public DateTimeOffset? DeletedAt { get; set; }

    /// <summary>A pasta dos arquivos do paciente no <c>IFileStore</c>.</summary>
    public static string FolderOf(Guid patientId) => patientId.ToString("N");
}
