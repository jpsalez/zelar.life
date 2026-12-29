using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;
using Zelar.Api.Common;
using Zelar.Api.Data;
using Zelar.Api.Modules.Assistant.Tools;
using Zelar.Api.Modules.Auth;

namespace Zelar.Api.Modules.Assistant;

public static class AssistantEndpoints
{
    public static void AddAssistant(this IServiceCollection services, IConfiguration configuration)
    {
        // Conferida na partida: um valor inválido só apareceria em uso, e derrubaria até a emergência por texto.
        services.AddOptions<AiOptions>().Bind(configuration.GetSection("Ai")).ValidateOnStart();
        services.AddSingleton<DailyBudget>();
        services.AddSingleton<IAssistantModel, ClaudeModel>();
        services.AddScoped<AssistantTools>();
        services.AddScoped<ToolLoop>();
        services.AddScoped<TurnStore>();
        services.AddScoped<AssistantChat>();
        services.AddScoped<AssistantEmergency>();
        services.AddScoped<HandoffAiSummary>();
        services.AddScoped<PrescriptionReader>();
        services.AddSingleton<SummaryLimiter>();
        services.AddScoped<VoiceTranscription>();
        services.AddSingleton<TranscriptionLimiter>();
        services.AddScoped<AgentWrites>();
        services.AddScoped<UndoSaved>();
        services.AddScoped<Proposer>();
        services.AddScoped<ProposalAnswers>();
        services.AddScoped<IAssistantTool, AddDelayReasonTool>();
        services.AddScoped<IAssistantTool, AddHandoffNoteTool>();
        services.AddScoped<IAssistantTool, AddSupplyTool>();
        services.AddScoped<IAssistantTool, AddTaskTool>();
        services.AddScoped<IAssistantTool, AskChoiceTool>();
        services.AddScoped<IAssistantTool, ClaimSupplyTool>();
        services.AddScoped<IAssistantTool, CompleteSupplyTool>();
        services.AddScoped<IAssistantTool, DayTasksTool>();
        services.AddScoped<IAssistantTool, DeleteAccountTool>();
        services.AddScoped<IAssistantTool, MyAccountsTool>();
        services.AddScoped<IAssistantTool, RecordCareTool>();
        services.AddScoped<IAssistantTool, SaveAccountTool>();
        services.AddScoped<IAssistantTool, UpdateAccountTool>();
        services.AddScoped<IAssistantTool, LatestHandoffTool>();
        services.AddScoped<IAssistantTool, PatientSummaryTool>();
        services.AddScoped<IAssistantTool, PendingItemsTool>();
        services.AddScoped<IAssistantTool, PlanTool>();
        services.AddScoped<IAssistantTool, ProposeAccessChangeTool>();
        services.AddScoped<IAssistantTool, ProposeMessageTool>();
        services.AddScoped<IAssistantTool, ProposePlanChangeTool>();
        services.AddScoped<IAssistantTool, ProposeReportTool>();
        services.AddScoped<IAssistantTool, ProposeScheduleChangeTool>();
        services.AddScoped<IAssistantTool, ProposeSupplyRemovalTool>();
        services.AddScoped<IAssistantTool, RecordsTool>();
        services.AddScoped<IAssistantTool, RememberFactTool>();
        services.AddScoped<IAssistantTool, ScheduleTool>();
        services.AddScoped<IAssistantTool, SearchKnowledgeTool>();
        services.AddScoped<KnowledgeSearch>();
        services.AddScoped<IAssistantTool, SuppliesTool>();
    }

    public static void MapAssistant(this IEndpointRouteBuilder api)
    {
        var assistant = api.MapGroup("/patients/{patientId:guid}/assistant").Requires(Permission.UseAssistant);
        assistant.MapGet("/messages", GetMessagesAsync);
        assistant.MapPost("/messages", SendAsync);
        assistant.MapPost("/messages/{messageId:guid}/confirm", ConfirmAsync);
        assistant.MapPost("/messages/{messageId:guid}/cancel", CancelAsync);
        assistant.MapPost("/messages/{messageId:guid}/undo", UndoAsync);
        assistant.MapGet("/actions", GetActionsAsync).Requires(Permission.ManageData);
        var patient = api.MapGroup("/patients/{patientId:guid}");
        patient.MapPost("/handoffs/draft/ai-summary", SummarizeHandoffAsync).Requires(Permission.View);
        patient.MapPost("/plan/prescription-readings", ReadPrescriptionAsync).Requires(Permission.Edit)
            .AcceptsUpload(PrescriptionReader.MaxBodyBytes);
        patient.MapPost("/transcriptions", TranscribeAsync).Requires(Permission.UseAssistant)
            .AcceptsUpload(VoiceTranscription.MaxBodyBytes);
    }

    private static void AcceptsUpload(this RouteHandlerBuilder route, int maxBodyBytes) =>
        route.WithMetadata(new RequestSizeLimitAttribute(maxBodyBytes))
            // Sem arquivo temporário: nem a foto original, com o local, nem o áudio vão para o disco.
            .WithFormOptions(memoryBufferThreshold: maxBodyBytes)
            // A conta vem no cabeçalho, não em cookie.
            .DisableAntiforgery();

    private static Task<Message> ConfirmAsync(
        Guid patientId, Guid messageId, ClaimsPrincipal principal, ProposalAnswers answers,
        CancellationToken cancellationToken) =>
        answers.ConfirmAsync(patientId, principal.UserId(), messageId, cancellationToken);

    private static Task<Message> CancelAsync(
        Guid patientId, Guid messageId, ClaimsPrincipal principal, ProposalAnswers answers,
        CancellationToken cancellationToken) =>
        answers.CancelAsync(patientId, principal.UserId(), messageId, cancellationToken);

    private static Task<Message> UndoAsync(
        Guid patientId, Guid messageId, ClaimsPrincipal principal, UndoSaved undo,
        CancellationToken cancellationToken) =>
        undo.UndoAsync(patientId, principal.UserId(), messageId, cancellationToken);

    private static Task<AgentActionResponse[]> GetActionsAsync(
        Guid patientId, long? before, ZelarDbContext database, CancellationToken cancellationToken) =>
        AssistantQueries.ActionsAsync(database, patientId, before, AssistantQueries.PageSize, cancellationToken);

    private static async Task<AiSummary> SummarizeHandoffAsync(
        Guid patientId, ClaimsPrincipal principal, HandoffAiSummary summary,
        CancellationToken cancellationToken) =>
        new(await summary.SuggestAsync(patientId, principal.UserId(), cancellationToken));

    private static Task<PrescriptionMedication[]> ReadPrescriptionAsync(
        Guid patientId, IFormFile photo, ClaimsPrincipal principal, PrescriptionReader reader,
        CancellationToken cancellationToken) =>
        reader.ReadAsync(patientId, principal.UserId(), photo, cancellationToken);

    private static Task<Transcript> TranscribeAsync(
        Guid patientId, IFormFileCollection files, [FromForm] int? seconds, ClaimsPrincipal principal,
        VoiceTranscription transcription, CancellationToken cancellationToken) =>
        transcription.TranscribeAsync(patientId, principal.UserId(), files, seconds, cancellationToken);

    private static Task<MessagePage> GetMessagesAsync(
        Guid patientId, long? before, int? limit, ClaimsPrincipal principal, ZelarDbContext database,
        CancellationToken cancellationToken) =>
        AssistantQueries.PageAsync(database, patientId, principal.UserId(), before, limit, cancellationToken);

    private static async Task<IResult> SendAsync(
        Guid patientId, MessageDraft draft, ClaimsPrincipal principal, AssistantChat chat,
        CancellationToken cancellationToken)
    {
        if (draft.Id == Guid.Empty)
        {
            return Results.ValidationProblem(new Dictionary<string, string[]> { ["id"] = ["Informe o id."] });
        }

        return Results.Ok(await chat.SendAsync(patientId, principal.UserId(), draft, cancellationToken));
    }
}
