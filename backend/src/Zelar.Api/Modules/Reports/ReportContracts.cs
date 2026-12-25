using System.Text.Json;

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

public record ReportSummary(
    Guid Id, ReportType Type, DateOnly From, DateOnly To, string GeneratedBy, DateTimeOffset GeneratedAt);

public record ReportResponse(
    Guid Id, Guid PatientId, ReportType Type, DateOnly From, DateOnly To, string GeneratedBy,
    DateTimeOffset GeneratedAt, ReportHeader Header, ReportBlock[] Blocks, string[] Questions, Guid[] NoteIds,
    bool WithoutAi, bool Incomplete, uint Version)
{
    public static ReportResponse Of(Report report, string generatedBy) => new(
        report.Id, report.PatientId, report.Type, report.From, report.To, generatedBy, report.CreatedAt,
        report.Header, report.Blocks, report.Questions, report.AccountIds, report.WithoutAi, report.Incomplete,
        report.Version);
}

public record ExportedReport(ReportResponse Report, SourceRecord[] Sources, JsonElement? AiDraft);
