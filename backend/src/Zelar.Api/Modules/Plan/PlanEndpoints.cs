using System.Data;
using System.Security.Claims;
using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Validation;
using Zelar.Api.Common;
using Zelar.Api.Data;
using Zelar.Api.Modules.Auth;
using Zelar.Api.Modules.Patients;

namespace Zelar.Api.Modules.Plan;

public static class PlanEndpoints
{
    private const int HistoryPageSize = 50;

    public static void MapPlan(this IEndpointRouteBuilder api)
    {
        var plan = api.MapGroup("/patients/{patientId:guid}/plan");
        plan.MapGet("", GetAsync).Requires(Permission.View);
        plan.MapGet("/history", GetHistoryAsync).Requires(Permission.Edit);
        api.MapPost("/patients/{patientId:guid}/plan-changes/{versionId:guid}/seen", SeeChangeAsync)
            .Requires(Permission.View);
        MapItems<MedicationData>(plan.MapGroup("/medications"), PlanItemKind.Medication);
        MapItems<RoutineItemData>(plan.MapGroup("/routines"), PlanItemKind.Routine);
    }

    private static void MapItems<TData>(RouteGroupBuilder items, PlanItemKind kind)
        where TData : PlanData
    {
        // Na rotina, quem pode mais é decidido ao gravar: a de um dia só é de qualquer membro.
        var write = kind == PlanItemKind.Routine ? Permission.RecordCare : Permission.Edit;
        items.MapPost("", (
            Guid patientId, [SkipValidation] NewPlanItem<TData> request, ClaimsPrincipal principal, ZelarDbContext database,
            TimeProvider clock, CancellationToken cancellationToken) =>
            CreateAsync(patientId, kind, request, principal.UserId(), database, clock, cancellationToken))
            .Requires(write);
        items.MapPut("/{itemId:guid}", (
            Guid patientId, Guid itemId, [SkipValidation] PlanItemChange<TData> request, ClaimsPrincipal principal,
            ZelarDbContext database, TimeProvider clock, CancellationToken cancellationToken) =>
            UpdateAsync(patientId, kind, itemId, request, principal.UserId(), database, clock, cancellationToken))
            .Requires(write);
        items.MapPost("/{itemId:guid}/suspend", (
            Guid patientId, Guid itemId, SuspendRequest request, ClaimsPrincipal principal, ZelarDbContext database,
            TimeProvider clock, CancellationToken cancellationToken) =>
            ChangeStatusAsync(
                patientId, kind, itemId, request.Version, request.EffectiveFrom, request.Reason.Trim(),
                principal.UserId(), database, clock, cancellationToken))
            .Requires(Permission.Edit);
        items.MapPost("/{itemId:guid}/reactivate", (
            Guid patientId, Guid itemId, ReactivateRequest request, ClaimsPrincipal principal,
            ZelarDbContext database, TimeProvider clock, CancellationToken cancellationToken) =>
            ChangeStatusAsync(
                patientId, kind, itemId, request.Version, request.EffectiveFrom, null, principal.UserId(), database,
                clock, cancellationToken))
            .Requires(Permission.Edit);
        items.MapDelete("/{itemId:guid}", (
            Guid patientId, Guid itemId, uint version, ClaimsPrincipal principal, ZelarDbContext database,
            TimeProvider clock, CancellationToken cancellationToken) =>
            DeleteAsync(patientId, kind, itemId, version, principal.UserId(), database, clock, cancellationToken))
            .Requires(write);
    }

    private static async Task<CarePlan> GetAsync(
        Guid patientId, ClaimsPrincipal principal, ZelarDbContext database, TimeProvider clock,
        CancellationToken cancellationToken)
    {
        // A versão do plano e os itens precisam ser do mesmo momento.
        await using var transaction = await database.Database.BeginTransactionAsync(
            IsolationLevel.RepeatableRead, cancellationToken);
        var patient = await database.Patients.SingleAsync(patient => patient.Id == patientId, cancellationToken);
        return await PlanQueries.CurrentAsync(
            database, patient, principal.UserId(), clock.GetUtcNow(), cancellationToken);
    }

    private static async Task<IResult> SeeChangeAsync(
        Guid patientId, Guid versionId, PlanChangeSeenRequest request, ClaimsPrincipal principal,
        ZelarDbContext database, CancellationToken cancellationToken)
    {
        await PlanChanges.ConfirmAsync(
            database, principal.UserId(), patientId, versionId, request.SeenAt, fromOutbox: false,
            cancellationToken);
        return Results.NoContent();
    }

    /// <summary>O cursor é o id da última linha recebida.</summary>
    private static async Task<HistoryEntry[]> GetHistoryAsync(
        Guid patientId, Guid? cursor, ZelarDbContext database, CancellationToken cancellationToken)
    {
        var versions =
            from item in database.PlanItems
            where item.PatientId == patientId
            join version in database.PlanItemVersions on item.Id equals version.PlanItemId
            select new { item.Kind, version };
        var before = int.MaxValue;
        if (cursor is not null)
        {
            before = await versions.Where(row => row.version.Id == cursor)
                .Select(row => (int?)row.version.PlanVersion)
                .SingleOrDefaultAsync(cancellationToken)
                ?? throw new ApiError(400, "validation", "Confira os dados enviados.");
        }

        var rows = await (
            from row in versions
            where row.version.PlanVersion < before
            join user in database.Users on row.version.AuthorUserId equals user.Id
            join previous in database.PlanItemVersions on row.version.PreviousId equals (Guid?)previous.Id into earlier
            from previous in earlier.DefaultIfEmpty()
            orderby row.version.PlanVersion descending
            select new { row.Kind, Version = row.version, Previous = previous, By = user.Name })
            .Take(HistoryPageSize)
            .ToListAsync(cancellationToken);
        return [.. rows.Select(row => ToHistory(row.Kind, row.Version, row.Previous, row.By))];
    }

    private static HistoryEntry ToHistory(
        PlanItemKind kind, PlanItemVersion version, PlanItemVersion? previous, string by)
    {
        const string Suspended = "Suspenso";
        var data = PlanQueries.Read(kind, version.Data);
        var earlier = previous is null ? null : PlanQueries.Read(kind, previous.Data);
        // Mudou o nome, a dose ou o tipo: os dois lados precisam dizer qual era.
        var renamed = earlier is not null && PlanText.Identity(earlier) != PlanText.Identity(data);
        string Side(PlanData side) =>
            renamed ? $"{PlanText.Identity(side)}: {PlanText.Describe(side)}" : PlanText.Describe(side);
        var after = Side(data);
        var before = earlier is null ? null : Side(earlier);
        (string? Before, string? After) entry = version.Action switch
        {
            PlanAction.Created => (null, after),
            PlanAction.Changed => (before, after),
            PlanAction.Suspended => (before, Suspended),
            PlanAction.Reactivated => (Suspended, after),
            PlanAction.Deleted => (before, null),
            _ => throw new ArgumentOutOfRangeException(nameof(version)),
        };
        return new(
            version.Id, version.CreatedAt, version.EffectiveFrom, by, PlanText.Heading(kind, version), entry.Before,
            entry.After, version.Action == PlanAction.Suspended ? version.SuspendedReason : null);
    }

    private static async Task<IResult> CreateAsync<TData>(
        Guid patientId, PlanItemKind kind, NewPlanItem<TData> request, Guid userId, ZelarDbContext database,
        TimeProvider clock, CancellationToken cancellationToken)
        where TData : PlanData
    {
        var data = PlanRules.Normalize(request.Input);
        if (PlanRules.Validate(data) is { Count: > 0 } errors)
        {
            return Results.ValidationProblem(errors);
        }

        var now = clock.GetUtcNow();
        var item = await PlanWriter.CreateAsync(
            database, userId, patientId, kind, data, request.EffectiveFrom, request.ConfirmAllergy, now,
            cancellationToken, request.Id);
        return Results.Json(PlanQueries.View(item, now), statusCode: StatusCodes.Status201Created);
    }

    private static async Task<IResult> UpdateAsync<TData>(
        Guid patientId, PlanItemKind kind, Guid itemId, PlanItemChange<TData> request, Guid userId,
        ZelarDbContext database, TimeProvider clock, CancellationToken cancellationToken)
        where TData : PlanData
    {
        var data = PlanRules.Normalize(request.Input);
        if (PlanRules.Validate(data) is { Count: > 0 } errors)
        {
            return Results.ValidationProblem(errors);
        }

        var now = clock.GetUtcNow();
        var item = await PlanWriter.UpdateAsync(
            database, userId, patientId, kind, itemId, request.Version, data, request.EffectiveFrom,
            request.ConfirmAllergy, now, cancellationToken);
        return Results.Ok(PlanQueries.View(item, now));
    }

    /// <summary>Com motivo, suspende; sem motivo, reativa.</summary>
    private static async Task<JsonObject> ChangeStatusAsync(
        Guid patientId, PlanItemKind kind, Guid itemId, uint version, DateTimeOffset? requested, string? reason,
        Guid userId, ZelarDbContext database, TimeProvider clock, CancellationToken cancellationToken)
    {
        var now = clock.GetUtcNow();
        var item = await PlanWriter.ChangeStatusAsync(
            database, userId, patientId, kind, itemId, version, requested, reason, now, cancellationToken);
        return PlanQueries.View(item, now);
    }

    private static async Task<IResult> DeleteAsync(
        Guid patientId, PlanItemKind kind, Guid itemId, uint version, Guid userId, ZelarDbContext database,
        TimeProvider clock, CancellationToken cancellationToken)
    {
        await PlanWriter.DeleteAsync(
            database, userId, patientId, kind, itemId, version, clock.GetUtcNow(), cancellationToken);
        return Results.NoContent();
    }
}
