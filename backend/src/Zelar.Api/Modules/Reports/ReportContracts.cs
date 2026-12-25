using System.Text.Json;
using System.Text.Json.Serialization;

namespace Zelar.Api.Modules.Reports;

/// <summary>O pedido de um relatório; as datas são locais e as duas entram.</summary>
/// <param name="Id">Criado no aparelho, para o reenvio não gerar outro.</param>
public record ReportDraft(
    ReportType Type, DateOnly From, DateOnly To, bool WithoutAi = false, bool AllowIncomplete = false,
    Guid? Id = null);

public record SourcesRequest(Guid[] Ids);

/// <summary>O que não vem não muda.</summary>
public record SentenceRequest(uint Version, string? Text = null, bool? Removed = null);

public record QuestionsRequest(string[] Questions, uint Version);

public record ReportAccountsRequest(Guid[] AccountIds, uint Version);

public record ReviewRequest(uint Version);

public record ReportLinkResponse(string Url, DateTimeOffset ExpiresAt);

/// <param name="LinkExpiresAt">Só do link ativo e não vencido.</param>
public record ReportSummary(
    Guid Id, ReportType Type, DateOnly From, DateOnly To, string GeneratedBy, DateTimeOffset GeneratedAt,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] DateTimeOffset? ReviewedAt,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] DateTimeOffset? LinkExpiresAt);

public record ReportResponse(
    Guid Id, Guid PatientId, ReportType Type, DateOnly From, DateOnly To, string GeneratedBy,
    DateTimeOffset GeneratedAt, ReportHeader Header, ReportBlock[] Blocks, string[] Questions, Guid[] NoteIds,
    bool WithoutAi, bool Incomplete, uint Version, string? ReviewedBy, DateTimeOffset? ReviewedAt,
    ReportLinkResponse? Link)
{
    public static ReportResponse Of(
        Report report, string generatedBy, string? reviewedBy, ReportLinkResponse? link) => new(
        report.Id, report.PatientId, report.Type, report.From, report.To, generatedBy, report.CreatedAt,
        report.Header, report.Blocks, report.Questions, report.AccountIds, report.WithoutAi, report.Incomplete,
        report.Version, reviewedBy, report.ReviewedAt, link);
}

/// <summary>Sem a URL: o arquivo exportado não pode abrir o relatório.</summary>
public record ExportedReportLink(
    string CreatedBy, DateTimeOffset CreatedAt, DateTimeOffset ExpiresAt, DateTimeOffset? RevokedAt);

public record ExportedReport(
    ReportResponse Report, SourceRecord[] Sources, JsonElement? AiDraft, ExportedReportLink[] Links);
