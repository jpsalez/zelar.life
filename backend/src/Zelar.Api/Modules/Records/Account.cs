namespace Zelar.Api.Modules.Records;

/// <summary>
/// Um relato de situação desagradável (contrato 9.3a), com as palavras de quem contou. Só o autor e o responsável o
/// veem, e o texto não vai para aviso, log, histórico de ações nem auditoria.
/// </summary>
public class Account
{
    public required Guid Id { get; init; }
    public required Guid PatientId { get; init; }
    public required Guid AuthorUserId { get; init; }
    public required string What { get; set; }
    public required DateTimeOffset OccurredAt { get; set; }
    public string? Involved { get; set; }
    public required DateTimeOffset CreatedAt { get; init; }
    public required DateTimeOffset UpdatedAt { get; set; }
    public DateTimeOffset? DeletedAt { get; set; }

    /// <summary>O texto de antes da última correção, para desfazê-la.</summary>
    public string? Previous { get; set; }
    public uint Version { get; set; }
}

/// <summary>O que a pessoa conta.</summary>
public record AccountText(string What, DateTimeOffset OccurredAt, string? Involved);
