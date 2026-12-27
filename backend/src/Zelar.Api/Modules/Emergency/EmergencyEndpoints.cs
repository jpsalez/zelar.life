using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;
using Zelar.Api.Common;
using Zelar.Api.Data;
using Zelar.Api.Jobs;
using Zelar.Api.Modules.Auth;

namespace Zelar.Api.Modules.Emergency;

public static class EmergencyEndpoints
{
    public static void MapEmergencies(this IEndpointRouteBuilder api)
    {
        // Mesmo com a confirmação de e-mail exigida: quem já é membro não fica sem pedir socorro.
        var emergencies = api.MapGroup("/patients/{patientId:guid}/emergencies").AllowUnconfirmedEmail();
        // Sem o filtro de rota: quem foi removido ainda envia o que disparou antes.
        WakeDelivery(emergencies.MapPost("", TriggerAsync));
        emergencies.MapGet("/active", GetActiveAsync).Requires(Permission.View);
        WakeDelivery(emergencies.MapPost("/{id:guid}/responses", (
            Guid patientId, Guid id, RespondEmergencyRequest request, ClaimsPrincipal principal,
            ZelarDbContext database, TimeProvider clock, CancellationToken cancellationToken) =>
            EmergencyRules.RespondAsync(
                database, principal.UserId(), patientId, id, request, clock.GetUtcNow(), cancellationToken))
            .Requires(Permission.TriggerEmergency));
        WakeDelivery(emergencies.MapPost("/{id:guid}/close", (
            Guid patientId, Guid id, CloseEmergencyRequest request, ClaimsPrincipal principal,
            ZelarDbContext database, TimeProvider clock, CancellationToken cancellationToken) =>
            EmergencyRules.CloseAsync(
                database, principal.UserId(), patientId, id, request, clock.GetUtcNow(), cancellationToken))
            .Requires(Permission.TriggerEmergency));
        api.MapGet("/patients/{patientId:guid}/emergency-sheet", GetSheetAsync).Requires(Permission.View)
            .AllowUnconfirmedEmail();
    }

    /// <summary>Os envios da emergência saem logo depois do commit, sem esperar a volta do envio.</summary>
    private static void WakeDelivery(RouteHandlerBuilder route) => route.AddEndpointFilter(async (context, next) =>
    {
        var result = await next(context);
        context.HttpContext.RequestServices.GetRequiredService<DeliveryBell>().Ring();
        return result;
    });

    private static async Task<IResult> TriggerAsync(
        Guid patientId, TriggerEmergencyRequest request,
        [FromHeader(Name = "X-Device-Time")] string? deviceTime, ClaimsPrincipal principal,
        ZelarDbContext database, TimeProvider clock, CancellationToken cancellationToken)
    {
        var (view, created) = await EmergencyRules.TriggerAsync(
            database, principal.UserId(), patientId, request, deviceTime, clock.GetUtcNow(), ringOnce: false,
            cancellationToken);
        return Results.Json(view, statusCode: created ? StatusCodes.Status201Created : StatusCodes.Status200OK);
    }

    private static async Task<IResult> GetActiveAsync(
        Guid patientId, ClaimsPrincipal principal, ZelarDbContext database, TimeProvider clock,
        ILogger<Emergency> logger, CancellationToken cancellationToken)
    {
        var userId = principal.UserId();
        await EmergencyQueries.MarkSeenAsync(
            database, userId, patientId, clock.GetUtcNow(), logger, cancellationToken);
        return await EmergencyQueries.ActiveAsync(database, userId, patientId, cancellationToken) is { } view
            ? Results.Ok(view)
            : Results.NoContent();
    }

    private static async Task<EmergencySheetData> GetSheetAsync(
        Guid patientId, ClaimsPrincipal principal, ZelarDbContext database, TimeProvider clock,
        CancellationToken cancellationToken)
    {
        var patient = await database.Patients.FindAsync([patientId], cancellationToken) ?? throw ApiError.NotFound();
        var now = clock.GetUtcNow();
        var sheet = await EmergencyQueries.SheetAsync(database, patient, now, cancellationToken);
        database.AddAudit(patientId, principal.UserId(), "view", "EmergencySheet", patientId, now);
        await database.SaveChangesAsync(cancellationToken);
        return sheet;
    }
}
