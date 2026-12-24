using System.Data;
using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Zelar.Api.Common;
using Zelar.Api.Data;
using Zelar.Api.Modules.Auth;
using Zelar.Api.Modules.Plan;

namespace Zelar.Api.Modules.Records;

public static class RecordEndpoints
{
    public static void MapRecords(this IEndpointRouteBuilder api)
    {
        var patient = api.MapGroup("/patients/{patientId:guid}").Requires(Permission.View);
        patient.MapGet("/tasks", GetTasksAsync);
        patient.MapGet("/vitals-ranges", GetVitalsRangesAsync);
        patient.MapGet("/records", GetExtraRecordsAsync);
        patient.MapGet("/records/{recordId:guid}", GetRecordAsync);
        patient.MapPost("/records", CreateAsync);
        patient.MapPut("/records/{recordId:guid}", CorrectAsync);
        patient.MapPost("/records/{recordId:guid}/undo", UndoAsync);
    }

    private static async Task<CareTask[]> GetTasksAsync(
        Guid patientId, string date, ClaimsPrincipal principal, ZelarDbContext database, TimeProvider clock,
        CancellationToken cancellationToken)
    {
        var day = RecordRules.ParseDate(date);

        // O plano e os registros precisam ser do mesmo momento.
        await using var transaction = await database.Database.BeginTransactionAsync(
            IsolationLevel.RepeatableRead, cancellationToken);
        var patient = await database.Patients.SingleAsync(patient => patient.Id == patientId, cancellationToken);
        var now = clock.GetUtcNow();
        var items = await PlanQueries.ItemsAsync(database, patientId, cancellationToken);
        var since = DayTasks.AsNeededSince(items, now);
        var records = await database.CareRecords
            .AsNoTracking()
            .Include(record => record.Edits)
            .Where(record => record.PatientId == patientId && (record.ScheduledDate == day || record.At > since))
            .ToListAsync(cancellationToken);
        var context = await RecordQueries.ContextAsync(database, principal.UserId(), records, cancellationToken);
        return DayTasks.Generate(items, records, context, day, patient.TimeZone, now);
    }

    private static async Task<Dictionary<string, VitalsRange>> GetVitalsRangesAsync(
        Guid patientId, ZelarDbContext database, TimeProvider clock, CancellationToken cancellationToken) =>
        VitalsRules.Ranges(
            await PlanQueries.ItemsAsync(database, patientId, cancellationToken), clock.GetUtcNow());

    private static async Task<ExtraRecord[]> GetExtraRecordsAsync(
        Guid patientId, string date, string scope, ClaimsPrincipal principal, ZelarDbContext database,
        CancellationToken cancellationToken)
    {
        if (scope != "extra")
        {
            throw RecordRules.Invalid();
        }

        var day = RecordRules.ParseDate(date);
        var timeZone = await database.Patients
            .Where(patient => patient.Id == patientId)
            .Select(patient => patient.TimeZone)
            .SingleAsync(cancellationToken);
        var start = PatientTime.ToInstant(day, TimeOnly.MinValue, timeZone);
        var end = PatientTime.ToInstant(day.AddDays(1), TimeOnly.MinValue, timeZone);
        var records = await database.CareRecords
            .AsNoTracking()
            .Include(record => record.Edits)
            .Where(record => record.PatientId == patientId && record.ScheduledTime == null && record.DeletedAt == null
                && record.At >= start && record.At < end)
            .OrderBy(record => record.At).ThenBy(record => record.Id)
            .ToListAsync(cancellationToken);
        var context = await RecordQueries.ContextAsync(database, principal.UserId(), records, cancellationToken);
        return
        [
            .. records.Select(record => new ExtraRecord(
                CareRecordResponse.From(record, context), record.PlanItemId is null ? null : record.Title)),
        ];
    }

    private static async Task<CareRecordResponse> GetRecordAsync(
        Guid patientId, Guid recordId, ClaimsPrincipal principal, ZelarDbContext database,
        CancellationToken cancellationToken) =>
        await RecordQueries.ResponseAsync(
            database, principal.UserId(),
            await RecordQueries.FindAsync(database, patientId, recordId, cancellationToken), cancellationToken);

    private static async Task<IResult> CreateAsync(
        Guid patientId, RecordDraft draft, [FromHeader(Name = "X-Device-Time")] DateTimeOffset? deviceTime,
        ClaimsPrincipal principal, ZelarDbContext database, TimeProvider clock, CancellationToken cancellationToken)
    {
        var (record, created) = await RecordWriter.CreateAsync(
            database, principal.UserId(), patientId, draft, new(deviceTime, FromOutbox: false), clock.GetUtcNow(),
            cancellationToken);
        return created
            ? Results.Json(record, statusCode: StatusCodes.Status201Created)
            : Results.Ok(record);
    }

    private static async Task<CareRecordResponse> CorrectAsync(
        Guid patientId, Guid recordId, RecordChange change, ClaimsPrincipal principal, ZelarDbContext database,
        TimeProvider clock, CancellationToken cancellationToken) =>
        (await RecordWriter.CorrectAsync(
            database, principal.UserId(), patientId, recordId, change, fromOutbox: false, clock.GetUtcNow(),
            cancellationToken)).Record;

    private static async Task<IResult> UndoAsync(
        Guid patientId, Guid recordId, UndoRequest request, ClaimsPrincipal principal, ZelarDbContext database,
        TimeProvider clock, CancellationToken cancellationToken)
    {
        await RecordWriter.UndoAsync(
            database, principal.UserId(), patientId, recordId, request.CreatedAt, fromOutbox: false,
            clock.GetUtcNow(), cancellationToken);
        return Results.NoContent();
    }
}
