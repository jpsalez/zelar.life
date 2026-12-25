namespace Zelar.Api.Modules.Reports;

public enum ReportType
{
    Doctor,
    Family,
    Care,
    Incidents,
}

/// <summary>
/// Um retrato do momento (spec 07): o cabeçalho, os blocos e as fontes são guardados, e corrigir um registro depois
/// não os muda.
/// </summary>
public class Report
{
    public Guid Id { get; init; } = Guid.CreateVersion7();
    public required Guid PatientId { get; init; }
    public required ReportType Type { get; init; }

    /// <summary>Datas locais, as duas inclusive.</summary>
    public required DateOnly From { get; init; }
    public required DateOnly To { get; init; }
    public required Guid CreatedByUserId { get; init; }

    /// <summary>Quem gerou era responsável: ao deixar de ser, não o alcança mais, porque vê menos que ele.</summary>
    public required bool ByResponsible { get; init; }
    public required DateTimeOffset CreatedAt { get; init; }
    public required ReportHeader Header { get; init; }
    public required ReportBlock[] Blocks { get; set; }

    /// <summary>Os registros citados nos blocos, como eram.</summary>
    public required SourceRecord[] Sources { get; set; }
    public string[] Questions { get; set; } = [];

    /// <summary>Os relatos marcados.</summary>
    public Guid[] AccountIds { get; set; } = [];
    public required bool WithoutAi { get; init; }
    public required bool Incomplete { get; init; }
    public string? AiDraft { get; set; }
    public string? KnowledgeVersion { get; set; }
    public string? Model { get; set; }
    public string? Snapshot { get; set; }
    public Guid? ReviewedByUserId { get; set; }
    public DateTimeOffset? ReviewedAt { get; set; }
    public required DateTimeOffset ExpiresAt { get; init; }
    public uint Version { get; set; }
}

/// <summary>O link de 7 dias, criado na 6.3.</summary>
public class ReportLink
{
    public Guid Id { get; init; } = Guid.CreateVersion7();
    public required Guid ReportId { get; init; }
    public required Guid CreatedByUserId { get; init; }
    public required DateTimeOffset CreatedAt { get; init; }
    public required DateTimeOffset ExpiresAt { get; init; }
    public DateTimeOffset? RevokedAt { get; set; }
}
