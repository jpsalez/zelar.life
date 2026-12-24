using System.Security.Claims;
using Zelar.Api.Common;
using Zelar.Api.Data;
using Zelar.Api.Modules.Auth;

namespace Zelar.Api.Modules.Assistant;

public static class AssistantEndpoints
{
    public static void AddAssistant(this IServiceCollection services, IConfiguration configuration)
    {
        services.Configure<AiOptions>(configuration.GetSection("Ai"));
        services.AddSingleton<IAssistantModel, ClaudeModel>();
        services.AddScoped<AssistantTools>();
        services.AddScoped<ToolLoop>();
        services.AddScoped<TurnStore>();
        services.AddScoped<AssistantChat>();
    }

    public static void MapAssistant(this IEndpointRouteBuilder api)
    {
        var assistant = api.MapGroup("/patients/{patientId:guid}/assistant").Requires(Permission.UseAssistant);
        assistant.MapGet("/messages", GetMessagesAsync);
        assistant.MapPost("/messages", SendAsync);
    }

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
