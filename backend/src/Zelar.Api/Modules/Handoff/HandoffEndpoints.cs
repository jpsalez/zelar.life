using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using Zelar.Api.Common;
using Zelar.Api.Data;
using Zelar.Api.Modules.Auth;
using Zelar.Api.Modules.Shifts;
using Zelar.Api.Modules.Team;

namespace Zelar.Api.Modules.Handoff;

public static class HandoffEndpoints
{
    public static void MapHandoffs(this IEndpointRouteBuilder api)
    {
        var handoffs = api.MapGroup("/patients/{patientId:guid}/handoffs").Requires(Permission.View);
        handoffs.MapGet("", GetPageAsync);
        handoffs.MapGet("/to-receive", GetToReceiveAsync);
        handoffs.MapGet("/draft", GetDraftAsync);
        handoffs.MapGet("/{handoffId:guid}", GetAsync);
        handoffs.MapPost("/{handoffId:guid}/read", ReadAsync);
        api.MapHandoffAttachments();
    }

    private static Task<HandoffPage> GetPageAsync(
        Guid patientId, Guid? cursor, ClaimsPrincipal principal, ZelarDbContext database, TimeProvider clock,
        CancellationToken cancellationToken) =>
        HandoffQueries.PageAsync(
            database, principal.UserId(), patientId, cursor, clock.GetUtcNow(), cancellationToken);

    private static async Task<IResult> GetToReceiveAsync(
        Guid patientId, ClaimsPrincipal principal, ZelarDbContext database, TimeProvider clock,
        CancellationToken cancellationToken)
    {
        var (userId, now) = (principal.UserId(), clock.GetUtcNow());
        var roles = await PatientAccess.RolesAsync(database, userId, patientId, cancellationToken);
        if (!roles.Contains(Role.Responsible)
            && !await ShiftRules.IsOnShiftAsync(database, userId, patientId, now, cancellationToken))
        {
            throw new ApiError(403, "forbidden", "Inicie um turno para receber a passagem.");
        }

        return await HandoffQueries.LatestAsync(database, patientId, cancellationToken) is { } handoff
            ? Results.Ok(await HandoffQueries.ResponseAsync(database, userId, handoff, now, cancellationToken))
            : Results.NoContent();
    }

    private static Task<HandoffResponse> GetDraftAsync(
        Guid patientId, ClaimsPrincipal principal, ZelarDbContext database, TimeProvider clock,
        CancellationToken cancellationToken) =>
        HandoffQueries.DraftAsync(database, principal.UserId(), patientId, clock.GetUtcNow(), cancellationToken);

    private static async Task<HandoffResponse> GetAsync(
        Guid patientId, Guid handoffId, ClaimsPrincipal principal, ZelarDbContext database, TimeProvider clock,
        CancellationToken cancellationToken)
    {
        var (userId, now) = (principal.UserId(), clock.GetUtcNow());
        var visible = await HandoffQueries.VisibleAsync(database, userId, patientId, now, cancellationToken);
        var handoff = await visible.SingleOrDefaultAsync(handoff => handoff.Id == handoffId, cancellationToken)
            ?? throw ApiError.NotFound();
        return await HandoffQueries.ResponseAsync(database, userId, handoff, now, cancellationToken);
    }

    private static async Task<IResult> ReadAsync(
        Guid patientId, Guid handoffId, HandoffReadRequest request, ClaimsPrincipal principal,
        ZelarDbContext database, TimeProvider clock, CancellationToken cancellationToken)
    {
        await HandoffReads.ConfirmAsync(
            database, principal.UserId(), patientId, handoffId, request.ReadAt, fromOutbox: false,
            clock.GetUtcNow(), cancellationToken);
        return Results.NoContent();
    }
}
