using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Zelar.Api.Common;
using Zelar.Api.Data;
using Zelar.Api.Modules.Auth;
using Zelar.Api.Modules.Handoff;

namespace Zelar.Api.Modules.Shifts;

public static class ShiftEndpoints
{
    public static void MapShifts(this IEndpointRouteBuilder api)
    {
        var patient = api.MapGroup("/patients/{patientId:guid}/shifts").Requires(Permission.RecordCare);
        patient.MapPost("/start", StartAsync);
        patient.MapPost("/{shiftId:guid}/end", EndAsync);
        api.MapGet("/me/shifts/active", GetActiveAsync);
    }

    private static async Task<IResult> StartAsync(
        Guid patientId, StartShiftRequest request, [FromHeader(Name = "X-Device-Time")] DateTimeOffset? deviceTime,
        ClaimsPrincipal principal, ZelarDbContext database, TimeProvider clock, CancellationToken cancellationToken)
    {
        var now = clock.GetUtcNow();
        var (shift, created) = await ShiftWriter.StartAsync(
            database, principal.UserId(), patientId, request, new(deviceTime, FromOutbox: false), now,
            cancellationToken);
        var response = await ShiftQueries.ResponseAsync(database, shift, now, cancellationToken);
        return created
            ? Results.Json(response, statusCode: StatusCodes.Status201Created)
            : Results.Ok(response);
    }

    private static async Task<EndShiftResponse> EndAsync(
        Guid patientId, Guid shiftId, EndShiftRequest request,
        [FromHeader(Name = "X-Device-Time")] DateTimeOffset? deviceTime, ClaimsPrincipal principal,
        ZelarDbContext database, TimeProvider clock, CancellationToken cancellationToken)
    {
        var now = clock.GetUtcNow();
        var (shift, _) = await ShiftWriter.EndAsync(
            database, principal.UserId(), patientId, shiftId, request, new(deviceTime, FromOutbox: false), now,
            cancellationToken);
        return new(
            await ShiftQueries.ResponseAsync(database, shift, now, cancellationToken),
            await HandoffQueries.ForShiftAsync(database, principal.UserId(), shift.Id, now, cancellationToken));
    }

    /// <summary>Quem perde o acesso tem o turno encerrado, então o que está em andamento é sempre visível.</summary>
    private static async Task<IResult> GetActiveAsync(
        ClaimsPrincipal principal, ZelarDbContext database, TimeProvider clock, CancellationToken cancellationToken)
    {
        var userId = principal.UserId();
        var shift = await database.Shifts.Active()
            .SingleOrDefaultAsync(shift => shift.UserId == userId, cancellationToken);
        return shift is null
            ? Results.NoContent()
            : Results.Ok(await ShiftQueries.ResponseAsync(database, shift, clock.GetUtcNow(), cancellationToken));
    }
}
