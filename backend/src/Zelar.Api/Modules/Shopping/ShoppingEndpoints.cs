using System.Security.Claims;
using Zelar.Api.Common;
using Zelar.Api.Data;
using Zelar.Api.Modules.Auth;

namespace Zelar.Api.Modules.Shopping;

/// <summary>A lista de Reposição: qualquer membro vê, pede, assume e conclui.</summary>
public static class ShoppingEndpoints
{
    public static void MapShopping(this IEndpointRouteBuilder api)
    {
        var items = api.MapGroup("/patients/{patientId:guid}/supplies").Requires(Permission.View);
        items.MapGet("", (Guid patientId, ZelarDbContext database, TimeProvider clock, CancellationToken token) =>
            ShoppingQueries.ListAsync(database, patientId, clock.GetUtcNow(), token));
        items.MapPost("", AddAsync);
        items.MapPut("/{itemId:guid}", EditAsync);
        items.MapPost("/{itemId:guid}/claim", ClaimAsync);
        items.MapPost("/{itemId:guid}/release", ReleaseAsync);
        items.MapPost("/{itemId:guid}/complete", CompleteAsync);
        items.MapPost("/{itemId:guid}/undo", UndoAsync);
        items.MapDelete("/{itemId:guid}", RemoveAsync);
    }

    /// <summary>201 no item novo; 200 no reenvio e no nome que já estava na lista.</summary>
    private static async Task<IResult> AddAsync(
        Guid patientId, SupplyDraft draft, ClaimsPrincipal principal, ZelarDbContext database, TimeProvider clock,
        CancellationToken cancellationToken)
    {
        var (supply, action) = await ShoppingWriter.AddAsync(
            database, principal.UserId(), patientId, draft, fromOutbox: false, clock.GetUtcNow(), cancellationToken);
        return action == "create"
            ? Results.Json(supply, statusCode: StatusCodes.Status201Created)
            : Results.Ok(supply);
    }

    private static async Task<SupplyResponse> EditAsync(
        Guid patientId, Guid itemId, SupplyChange change, ClaimsPrincipal principal, ZelarDbContext database,
        TimeProvider clock, CancellationToken cancellationToken) =>
        (await ShoppingWriter.EditAsync(
            database, principal.UserId(), patientId, itemId, change, clock.GetUtcNow(), cancellationToken)).Supply;

    private static Task<SupplyResponse> ClaimAsync(
        Guid patientId, Guid itemId, ClaimsPrincipal principal, ZelarDbContext database, TimeProvider clock,
        CancellationToken cancellationToken) =>
        ActAsync(patientId, itemId, SupplyAction.Claim, principal, database, clock, cancellationToken);

    private static Task<SupplyResponse> CompleteAsync(
        Guid patientId, Guid itemId, ClaimsPrincipal principal, ZelarDbContext database, TimeProvider clock,
        CancellationToken cancellationToken) =>
        ActAsync(patientId, itemId, SupplyAction.Complete, principal, database, clock, cancellationToken);

    private static async Task<SupplyResponse> ReleaseAsync(
        Guid patientId, Guid itemId, ClaimsPrincipal principal, ZelarDbContext database, TimeProvider clock,
        CancellationToken cancellationToken) =>
        (await ShoppingWriter.ReleaseAsync(
            database, principal.UserId(), patientId, itemId, clock.GetUtcNow(), cancellationToken)).Supply;

    private static async Task<SupplyResponse> UndoAsync(
        Guid patientId, Guid itemId, ClaimsPrincipal principal, ZelarDbContext database, TimeProvider clock,
        CancellationToken cancellationToken) =>
        (await ShoppingWriter.UndoAsync(
            database, principal.UserId(), patientId, itemId, clock.GetUtcNow(), cancellationToken)).Supply;

    private static async Task<IResult> RemoveAsync(
        Guid patientId, Guid itemId, ClaimsPrincipal principal, ZelarDbContext database, TimeProvider clock,
        CancellationToken cancellationToken)
    {
        await ShoppingWriter.RemoveAsync(
            database, principal.UserId(), patientId, itemId, clock.GetUtcNow(), cancellationToken);
        return Results.NoContent();
    }

    private static async Task<SupplyResponse> ActAsync(
        Guid patientId, Guid itemId, SupplyAction action, ClaimsPrincipal principal, ZelarDbContext database,
        TimeProvider clock, CancellationToken cancellationToken)
    {
        var now = clock.GetUtcNow();
        return (await ShoppingWriter.ActAsync(
            database, principal.UserId(), patientId, new(itemId, action, now), fromOutbox: false, now,
            cancellationToken)).Supply;
    }
}
