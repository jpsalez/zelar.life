using System.Security.Claims;
using Zelar.Api.Common;
using Zelar.Api.Data;
using Zelar.Api.Modules.Auth;
using Zelar.Api.Modules.Records;

namespace Zelar.Api.Modules.Reports;

public static class ReportEndpoints
{
    // Cobre o maior fato: um remédio de meia em meia hora, por 90 dias, são 4320 doses.
    private const int MaxSourceIds = 10_000;

    public static void MapReports(this IEndpointRouteBuilder api)
    {
        var patient = api.MapGroup("/patients/{patientId:guid}/reports").Requires(Permission.GenerateReport);
        patient.MapPost("", CreateAsync);
        patient.MapGet("", ListAsync);
        var report = api.MapGroup("/reports/{reportId:guid}");
        report.MapGet("", GetAsync);
        report.MapPost("/sources", GetSourcesAsync);
        report.MapGet("/selectable-accounts", GetSelectableAccountsAsync);
        report.MapPut("/sentences/{sentenceId:guid}", PutSentenceAsync);
        report.MapPut("/questions", PutQuestionsAsync);
        report.MapPut("/accounts", PutAccountsAsync);
    }

    private static async Task<IResult> CreateAsync(
        Guid patientId, ReportDraft draft, ClaimsPrincipal principal, ZelarDbContext database,
        ReportGeneration generation, ReportLimiter limiter, CancellationToken cancellationToken)
    {
        var userId = principal.UserId();
        limiter.Take(userId);
        var report = await generation.CreateAsync(userId, patientId, draft, cancellationToken);
        return Results.Json(
            await ReportQueries.ResponseAsync(database, report, cancellationToken),
            statusCode: StatusCodes.Status201Created);
    }

    private static Task<ReportSummary[]> ListAsync(
        Guid patientId, ClaimsPrincipal principal, ZelarDbContext database, CancellationToken cancellationToken) =>
        ReportQueries.ListAsync(database, principal.UserId(), patientId, cancellationToken);

    private static async Task<ReportResponse> GetAsync(
        Guid reportId, ClaimsPrincipal principal, ZelarDbContext database, CancellationToken cancellationToken) =>
        await ReportQueries.ResponseAsync(
            database, await ReportQueries.FindAsync(database, principal.UserId(), reportId, cancellationToken),
            cancellationToken);

    /// <summary>Só o que o relatório cita; os demais ids são ignorados. POST porque os ids não cabem na URL.</summary>
    private static async Task<SourceRecord[]> GetSourcesAsync(
        Guid reportId, SourcesRequest request, ClaimsPrincipal principal, ZelarDbContext database,
        CancellationToken cancellationToken)
    {
        if (request.Ids is not { Length: <= MaxSourceIds })
        {
            throw RecordRules.Invalid($"Peça até {MaxSourceIds} fontes por vez.");
        }

        var report = await ReportQueries.FindAsync(database, principal.UserId(), reportId, cancellationToken);
        var ids = request.Ids.ToHashSet();
        return [.. report.Sources.Where(source => ids.Contains(source.Id))];
    }

    private static async Task<AccountResponse[]> GetSelectableAccountsAsync(
        Guid reportId, ClaimsPrincipal principal, ZelarDbContext database, CancellationToken cancellationToken) =>
        await ReportQueries.SelectableAccountsAsync(
            database, await ReportQueries.FindAsync(database, principal.UserId(), reportId, cancellationToken),
            cancellationToken);

    private static Task<ReportResponse> PutSentenceAsync(
        Guid reportId, Guid sentenceId, SentenceRequest request, ClaimsPrincipal principal,
        ZelarDbContext database, TimeProvider clock, CancellationToken cancellationToken) =>
        ReportEdits.SetSentenceAsync(
            database, principal.UserId(), reportId, sentenceId, request, clock.GetUtcNow(), cancellationToken);

    private static Task<ReportResponse> PutQuestionsAsync(
        Guid reportId, QuestionsRequest request, ClaimsPrincipal principal, ZelarDbContext database,
        TimeProvider clock, CancellationToken cancellationToken) =>
        ReportEdits.SetQuestionsAsync(
            database, principal.UserId(), reportId, request, clock.GetUtcNow(), cancellationToken);

    private static Task<ReportResponse> PutAccountsAsync(
        Guid reportId, ReportAccountsRequest request, ClaimsPrincipal principal, ZelarDbContext database,
        TimeProvider clock, CancellationToken cancellationToken) =>
        ReportEdits.SetAccountsAsync(
            database, principal.UserId(), reportId, request, clock.GetUtcNow(), cancellationToken);
}
