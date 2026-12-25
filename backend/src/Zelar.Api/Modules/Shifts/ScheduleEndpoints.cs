using System.Security.Claims;
using Zelar.Api.Common;
using Zelar.Api.Data;
using Zelar.Api.Modules.Auth;
using Zelar.Api.Modules.Records;

namespace Zelar.Api.Modules.Shifts;

public static class ScheduleEndpoints
{
    public static void MapSchedule(this IEndpointRouteBuilder api)
    {
        var patient = api.MapGroup("/patients/{patientId:guid}");
        patient.MapGet("/schedule", GetScheduleAsync).Requires(Permission.ViewFullSchedule);
        patient.MapGet("/caregivers", ScheduleQueries.CaregiversAsync).Requires(Permission.Edit);
        patient.MapPost("/shifts/check", CheckAsync).Requires(Permission.Edit);
        patient.MapGet("/shifts/export", ExportAsync).Requires(Permission.ExportShifts);
        patient.MapPost("/shifts", CreateAsync).Requires(Permission.Edit);
        patient.MapPut("/shifts/{shiftId:guid}", ReplaceAsync).Requires(Permission.Edit);
        patient.MapDelete("/shifts/{shiftId:guid}", DeleteAsync).Requires(Permission.Edit);
        patient.MapPost("/shifts/{shiftId:guid}/confirm", ConfirmAsync).Requires(Permission.View);
        patient.MapPost("/shifts/{shiftId:guid}/decline", DeclineAsync).Requires(Permission.View);
        patient.MapPost("/shift-requests", VolunteerAsync).Requires(Permission.VolunteerForShift);
        patient.MapPost("/shift-requests/{requestId:guid}/answer", AnswerAsync).Requires(Permission.Edit);
        patient.MapDelete("/shift-requests/{requestId:guid}", CancelRequestAsync).Requires(Permission.View);
        api.MapGet("/me/agenda", GetAgendaAsync);
        api.MapGet("/me/requests", GetRequestsAsync);
    }

    /// <summary>A ligação de enumeração na consulta só aceita o nome do C#.</summary>
    private static Scope ParseScope(string scope) =>
        Enum.TryParse<Scope>(scope, ignoreCase: true, out var parsed) && Enum.IsDefined(parsed)
            ? parsed
            : throw RecordRules.Invalid();

    private static Task<Schedule> GetScheduleAsync(
        Guid patientId, string from, string to, ZelarDbContext database, TimeProvider clock,
        CancellationToken cancellationToken)
    {
        var (first, end) = ScheduleQueries.ParseDays(from, to);
        return ScheduleQueries.ScheduleAsync(database, patientId, first, end, clock.GetUtcNow(), cancellationToken);
    }

    private static Task<Agenda> GetAgendaAsync(
        string from, string to, ClaimsPrincipal principal, ZelarDbContext database, TimeProvider clock,
        CancellationToken cancellationToken)
    {
        var (first, end) = ScheduleQueries.ParseDays(from, to);
        return ScheduleQueries.AgendaAsync(
            database, principal.UserId(), first, end, clock.GetUtcNow(), cancellationToken);
    }

    private static Task<ShiftRequestResponse[]> GetRequestsAsync(
        ClaimsPrincipal principal, ZelarDbContext database, TimeProvider clock,
        CancellationToken cancellationToken) =>
        ScheduleQueries.PendingRequestsAsync(database, principal.UserId(), clock.GetUtcNow(), cancellationToken);

    private static Task<ShiftWarning[]> CheckAsync(
        Guid patientId, ShiftInput input, ClaimsPrincipal principal, ZelarDbContext database, TimeProvider clock,
        CancellationToken cancellationToken, Guid? shiftId = null, string scope = "this") =>
        ShiftCheck.WarningsAsync(
            database, principal.UserId(), patientId, input, shiftId, ParseScope(scope), clock.GetUtcNow(),
            cancellationToken);

    private static async Task<IResult> ExportAsync(
        Guid patientId, string from, string to, ClaimsPrincipal principal, ZelarDbContext database,
        TimeProvider clock, HttpResponse response, CancellationToken cancellationToken)
    {
        var (first, end) = ScheduleQueries.ParseDays(from, to, ShiftExport.MaxDays);
        var csv = await ShiftExport.CsvAsync(
            database, principal.UserId(), patientId, first, end, clock.GetUtcNow(), cancellationToken);
        // Dado de saúde não fica em cache.
        response.Headers.CacheControl = "private, no-store";
        return Results.File(csv, "text/csv; charset=utf-8", "turnos.csv");
    }

    private static async Task<IResult> CreateAsync(
        Guid patientId, ShiftInput input, ClaimsPrincipal principal, ZelarDbContext database, TimeProvider clock,
        CancellationToken cancellationToken)
    {
        var now = clock.GetUtcNow();
        var shifts = await ScheduleWriter.CreateAsync(
            database, principal.UserId(), patientId, input, now, cancellationToken);
        return Results.Json(
            await ShiftQueries.ResponsesAsync(database, shifts, now, cancellationToken),
            statusCode: StatusCodes.Status201Created);
    }

    private static async Task<ShiftResponse[]> ReplaceAsync(
        Guid patientId, Guid shiftId, ShiftInput input, ClaimsPrincipal principal, ZelarDbContext database,
        TimeProvider clock, CancellationToken cancellationToken, string scope = "this")
    {
        var now = clock.GetUtcNow();
        var shifts = await ScheduleWriter.ReplaceAsync(
            database, principal.UserId(), patientId, shiftId, ParseScope(scope), input, now, cancellationToken);
        return await ShiftQueries.ResponsesAsync(database, shifts, now, cancellationToken);
    }

    private static async Task<IResult> DeleteAsync(
        Guid patientId, Guid shiftId, ClaimsPrincipal principal, ZelarDbContext database, TimeProvider clock,
        CancellationToken cancellationToken, string scope = "this")
    {
        await ScheduleWriter.DeleteAsync(
            database, principal.UserId(), patientId, shiftId, ParseScope(scope), clock.GetUtcNow(), cancellationToken);
        return Results.NoContent();
    }

    private static async Task<ShiftResponse> ConfirmAsync(
        Guid patientId, Guid shiftId, ConfirmShiftRequest? request, ClaimsPrincipal principal,
        ZelarDbContext database, TimeProvider clock, CancellationToken cancellationToken)
    {
        var now = clock.GetUtcNow();
        var shift = await ShiftAnswers.ConfirmAsync(
            database, principal.UserId(), patientId, shiftId, now, cancellationToken,
            request?.Scope ?? Scope.This);
        return await ShiftQueries.ResponseAsync(database, shift, now, cancellationToken);
    }

    private static async Task<IResult> DeclineAsync(
        Guid patientId, Guid shiftId, DeclineShiftRequest request, ClaimsPrincipal principal,
        ZelarDbContext database, TimeProvider clock, CancellationToken cancellationToken, string scope = "this")
    {
        await ShiftAnswers.DeclineAsync(
            database, principal.UserId(), patientId, shiftId, ParseScope(scope), request.Note, clock.GetUtcNow(),
            cancellationToken);
        return Results.NoContent();
    }

    private static async Task<IResult> VolunteerAsync(
        Guid patientId, VolunteerRequest input, ClaimsPrincipal principal, ZelarDbContext database,
        TimeProvider clock, CancellationToken cancellationToken)
    {
        var (request, created) = await ShiftRequestWriter.VolunteerAsync(
            database, principal.UserId(), patientId, input, clock.GetUtcNow(), cancellationToken);
        var response = await ScheduleQueries.RequestResponseAsync(database, request, cancellationToken);
        return created
            ? Results.Json(response, statusCode: StatusCodes.Status201Created)
            : Results.Ok(response);
    }

    private static async Task<ShiftRequestResponse> AnswerAsync(
        Guid patientId, Guid requestId, ShiftRequestAnswer answer, ClaimsPrincipal principal,
        ZelarDbContext database, TimeProvider clock, CancellationToken cancellationToken)
    {
        var request = await ShiftRequestWriter.AnswerAsync(
            database, principal.UserId(), patientId, requestId, answer, clock.GetUtcNow(), cancellationToken);
        return await ScheduleQueries.RequestResponseAsync(database, request, cancellationToken);
    }

    private static async Task<IResult> CancelRequestAsync(
        Guid patientId, Guid requestId, ClaimsPrincipal principal, ZelarDbContext database, TimeProvider clock,
        CancellationToken cancellationToken)
    {
        await ShiftRequestWriter.CancelAsync(
            database, principal.UserId(), patientId, requestId, clock.GetUtcNow(), cancellationToken);
        return Results.NoContent();
    }
}
