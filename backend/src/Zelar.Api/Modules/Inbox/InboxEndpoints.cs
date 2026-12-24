using System.Security.Claims;
using Zelar.Api.Common;
using Zelar.Api.Data;
using Zelar.Api.Modules.Auth;

namespace Zelar.Api.Modules.Inbox;

/// <summary>A caixa é sempre a de quem pede.</summary>
public static class InboxEndpoints
{
    public static void MapInbox(this IEndpointRouteBuilder api)
    {
        var inbox = api.MapGroup("/inbox");
        inbox.MapGet("", (
            ClaimsPrincipal principal, ZelarDbContext database, TimeProvider clock,
            CancellationToken cancellationToken, string filter = "all", Guid? patientId = null) =>
            InboxQueries.ListAsync(
                database, principal.UserId(), filter, patientId, clock.GetUtcNow(), cancellationToken));
        inbox.MapGet("/pending-count", async (
            ClaimsPrincipal principal, ZelarDbContext database, CancellationToken cancellationToken) =>
            new PendingCount(
                await InboxQueries.CountPendingAsync(database, principal.UserId(), cancellationToken)));
        inbox.MapPost("/{id:guid}/read", ReadAsync);
        inbox.MapPost("/read-all", async (
            ClaimsPrincipal principal, ZelarDbContext database, TimeProvider clock,
            CancellationToken cancellationToken, Guid? patientId = null) =>
        {
            await InboxQueries.ReadAllAsync(
                database, principal.UserId(), patientId, clock.GetUtcNow(), cancellationToken);
            return Results.NoContent();
        });
        inbox.MapPost("/{id:guid}/actions", (
            Guid id, InboxActionRequest request, ClaimsPrincipal principal, ZelarDbContext database,
            TimeProvider clock, CancellationToken cancellationToken) =>
            InboxActions.PerformAsync(
                database, principal.UserId(), id, request, clock.GetUtcNow(), cancellationToken));
        inbox.MapPost("/{id:guid}/undo", (
            Guid id, ClaimsPrincipal principal, ZelarDbContext database, TimeProvider clock,
            CancellationToken cancellationToken) =>
            InboxActions.UndoAsync(database, principal.UserId(), id, clock.GetUtcNow(), cancellationToken));
        MapQuestions(api);
    }

    private static void MapQuestions(IEndpointRouteBuilder api)
    {
        var questions = api.MapGroup("/patients/{patientId:guid}/questions").Requires(Permission.View);
        questions.MapGet("", (
            Guid patientId, ClaimsPrincipal principal, ZelarDbContext database,
            CancellationToken cancellationToken) =>
            QuestionRules.ListAsync(database, principal.UserId(), patientId, cancellationToken));
        questions.MapPost("", async (
            Guid patientId, QuestionRequest request, ClaimsPrincipal principal, ZelarDbContext database,
            TimeProvider clock, CancellationToken cancellationToken) =>
        {
            var (question, created) = await QuestionRules.AskAsync(
                database, principal.UserId(), patientId, request, clock.GetUtcNow(), cancellationToken);
            return Results.Json(
                question, statusCode: created ? StatusCodes.Status201Created : StatusCodes.Status200OK);
        });
        questions.MapPost("/{id:guid}/answer", (
            Guid patientId, Guid id, AnswerRequest request, ClaimsPrincipal principal, ZelarDbContext database,
            TimeProvider clock, CancellationToken cancellationToken) =>
            QuestionRules.AnswerAsync(
                database, principal.UserId(), patientId, id, request.Text, clock.GetUtcNow(), cancellationToken))
            .Requires(Permission.Edit);
    }

    private static async Task<IResult> ReadAsync(
        Guid id, ClaimsPrincipal principal, ZelarDbContext database, TimeProvider clock,
        CancellationToken cancellationToken)
    {
        var (item, _) = await InboxQueries.FindAsync(database, principal.UserId(), id, cancellationToken);
        await InboxQueries.ReadAsync(database, item, clock.GetUtcNow(), cancellationToken);
        return Results.NoContent();
    }
}
