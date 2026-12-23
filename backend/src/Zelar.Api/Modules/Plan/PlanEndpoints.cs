using System.Data;
using System.Security.Claims;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Validation;
using Zelar.Api.Common;
using Zelar.Api.Data;
using Zelar.Api.Modules.Auth;
using Zelar.Api.Modules.Inbox;
using Zelar.Api.Modules.Patients;

namespace Zelar.Api.Modules.Plan;

public static class PlanEndpoints
{
    private const int HistoryPageSize = 50;
    private static readonly TimeSpan PastTolerance = TimeSpan.FromMinutes(5);
    private static readonly TimeSpan DeleteWindow = TimeSpan.FromHours(24);

    public static void MapPlan(this IEndpointRouteBuilder api)
    {
        var plan = api.MapGroup("/patients/{patientId:guid}/plan");
        plan.MapGet("", GetAsync).Requires(Permission.View);
        plan.MapGet("/history", GetHistoryAsync).Requires(Permission.Edit);
        MapItems<MedicationData>(plan.MapGroup("/medications"), PlanItemKind.Medication);
        MapItems<RoutineItemData>(plan.MapGroup("/routines"), PlanItemKind.Routine);
    }

    private static void MapItems<TData>(RouteGroupBuilder items, PlanItemKind kind)
        where TData : PlanData
    {
        items.Requires(Permission.Edit);
        items.MapPost("", (
            Guid patientId, [SkipValidation] NewPlanItem<TData> request, ClaimsPrincipal principal, ZelarDbContext database,
            TimeProvider clock, CancellationToken cancellationToken) =>
            CreateAsync(patientId, kind, request, principal.UserId(), database, clock, cancellationToken));
        items.MapPut("/{itemId:guid}", (
            Guid patientId, Guid itemId, [SkipValidation] PlanItemChange<TData> request, ClaimsPrincipal principal,
            ZelarDbContext database, TimeProvider clock, CancellationToken cancellationToken) =>
            UpdateAsync(patientId, kind, itemId, request, principal.UserId(), database, clock, cancellationToken));
        items.MapPost("/{itemId:guid}/suspend", (
            Guid patientId, Guid itemId, SuspendRequest request, ClaimsPrincipal principal, ZelarDbContext database,
            TimeProvider clock, CancellationToken cancellationToken) =>
            ChangeStatusAsync(
                patientId, kind, itemId, request.Version, request.EffectiveFrom, request.Reason.Trim(),
                principal.UserId(), database, clock, cancellationToken));
        items.MapPost("/{itemId:guid}/reactivate", (
            Guid patientId, Guid itemId, ReactivateRequest request, ClaimsPrincipal principal,
            ZelarDbContext database, TimeProvider clock, CancellationToken cancellationToken) =>
            ChangeStatusAsync(
                patientId, kind, itemId, request.Version, request.EffectiveFrom, null, principal.UserId(), database,
                clock, cancellationToken));
        items.MapDelete("/{itemId:guid}", (
            Guid patientId, Guid itemId, uint version, ClaimsPrincipal principal, ZelarDbContext database,
            TimeProvider clock, CancellationToken cancellationToken) =>
            DeleteAsync(patientId, kind, itemId, version, principal.UserId(), database, clock, cancellationToken));
    }

    private static async Task<CarePlan> GetAsync(
        Guid patientId, ZelarDbContext database, TimeProvider clock, CancellationToken cancellationToken)
    {
        // A versão do plano e os itens precisam ser do mesmo momento.
        await using var transaction = await database.Database.BeginTransactionAsync(
            IsolationLevel.RepeatableRead, cancellationToken);
        var patient = await database.Patients.SingleAsync(patient => patient.Id == patientId, cancellationToken);
        var now = clock.GetUtcNow();
        var items = (await PlanQueries.ItemsAsync(database, patientId, cancellationToken))
            .Where(item => item.DeletedAt is null)
            .ToLookup(item => item.Kind);
        return new(
            patient.PlanVersion,
            [.. items[PlanItemKind.Medication].Select(item => PlanQueries.View(item, now))],
            [.. items[PlanItemKind.Routine].Select(item => PlanQueries.View(item, now))],
            await PlanQueries.NotesAsync(database, patientId, cancellationToken),
            await PlanQueries.ContactsAsync(database, patientId, cancellationToken));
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
        var after = PlanText.Describe(data);
        var before = previous is null ? null : PlanText.Describe(PlanQueries.Read(kind, previous.Data));
        (string Verb, string? Before, string? After) entry = version.Action switch
        {
            PlanAction.Created => ("Adicionou", null, after),
            PlanAction.Changed => ("Mudou", before, after),
            PlanAction.Suspended => ("Suspendeu", before, Suspended),
            PlanAction.Reactivated => ("Reativou", Suspended, after),
            PlanAction.Deleted => ("Excluiu", before, null),
            _ => throw new ArgumentOutOfRangeException(nameof(version)),
        };
        return new(
            version.Id, version.CreatedAt, version.EffectiveFrom, by, $"{entry.Verb} {PlanText.Title(data)}",
            entry.Before, entry.After,
            version.Action == PlanAction.Suspended ? version.SuspendedReason : null);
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
        var effectiveFrom = EffectiveFrom(request.EffectiveFrom, now);
        await using var transaction = await database.Database.BeginTransactionAsync(cancellationToken);
        var patient = await LockForChangeAsync(database, userId, patientId, cancellationToken);
        if (!request.ConfirmAllergy)
        {
            CheckAllergy(data, patient);
        }

        var item = new PlanItem
        {
            PatientId = patientId,
            Kind = kind,
            CreatedAt = now,
            CreatedByUserId = userId,
        };
        database.Add(item);
        await SaveVersionAsync(
            database, patient, item, null, PlanAction.Created, PlanItemStatus.Active, null, Serialize(data),
            effectiveFrom, userId, now, cancellationToken);
        await transaction.CommitAsync(cancellationToken);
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
        var effectiveFrom = EffectiveFrom(request.EffectiveFrom, now);
        await using var transaction = await database.Database.BeginTransactionAsync(cancellationToken);
        var patient = await LockForChangeAsync(database, userId, patientId, cancellationToken);
        var item = await FindAsync(database, patientId, kind, itemId, request.Version, now, cancellationToken);
        var previous = Previous(item, effectiveFrom);
        var json = Serialize(data);
        // Salvar sem mudar nada não pode virar linha no Histórico nem aviso de mudança.
        if (JsonNode.DeepEquals(JsonNode.Parse(json), JsonNode.Parse(previous.Data))
            && !Superseded(item, effectiveFrom, now).Any())
        {
            return Results.Ok(PlanQueries.View(item, now));
        }

        if (!request.ConfirmAllergy && data.Name != PlanQueries.Read(kind, previous.Data).Name)
        {
            CheckAllergy(data, patient);
        }

        await SaveVersionAsync(
            database, patient, item, previous, PlanAction.Changed, previous.Status, previous.SuspendedReason, json,
            effectiveFrom, userId, now, cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return Results.Ok(PlanQueries.View(item, now));
    }

    /// <summary>Com motivo, suspende; sem motivo, reativa.</summary>
    private static async Task<JsonObject> ChangeStatusAsync(
        Guid patientId, PlanItemKind kind, Guid itemId, uint version, DateTimeOffset? requested, string? reason,
        Guid userId, ZelarDbContext database, TimeProvider clock, CancellationToken cancellationToken)
    {
        var now = clock.GetUtcNow();
        var effectiveFrom = EffectiveFrom(requested, now);
        await using var transaction = await database.Database.BeginTransactionAsync(cancellationToken);
        var patient = await LockForChangeAsync(database, userId, patientId, cancellationToken);
        var item = await FindAsync(database, patientId, kind, itemId, version, now, cancellationToken);
        var previous = Previous(item, effectiveFrom);
        var (action, status) = reason is null
            ? (PlanAction.Reactivated, PlanItemStatus.Active)
            : (PlanAction.Suspended, PlanItemStatus.Suspended);
        // Repetir a situação atual só vale para cancelar uma mudança de situação agendada.
        if (previous.Status == status
            && Superseded(item, effectiveFrom, now).All(scheduled => scheduled.Status == status))
        {
            throw reason is null
                ? new ApiError(409, "not_suspended", "Este item não está suspenso.")
                : new ApiError(409, "already_suspended", "Este item já está suspenso.");
        }

        await SaveVersionAsync(
            database, patient, item, previous, action, status, reason, previous.Data, effectiveFrom, userId, now,
            cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return PlanQueries.View(item, now);
    }

    private static async Task<IResult> DeleteAsync(
        Guid patientId, PlanItemKind kind, Guid itemId, uint version, Guid userId, ZelarDbContext database,
        TimeProvider clock, CancellationToken cancellationToken)
    {
        var now = clock.GetUtcNow();
        await using var transaction = await database.Database.BeginTransactionAsync(cancellationToken);
        var patient = await LockForChangeAsync(database, userId, patientId, cancellationToken);
        var item = await FindAsync(database, patientId, kind, itemId, version, now, cancellationToken);
        if (now - item.CreatedAt >= DeleteWindow)
        {
            throw new ApiError(409, "delete_window_expired", "Depois de 24 horas só é possível suspender.");
        }

        var previous = Previous(item, now);
        item.DeletedAt = now;
        await SaveVersionAsync(
            database, patient, item, previous, PlanAction.Deleted, previous.Status, previous.SuspendedReason,
            previous.Data, now, userId, now, cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return Results.NoContent();
    }

    /// <summary>Ausente vale agora; o atraso tolerado do relógio de quem pede também.</summary>
    private static DateTimeOffset EffectiveFrom(DateTimeOffset? requested, DateTimeOffset now)
    {
        if (requested < now - PastTolerance)
        {
            throw new ApiError(400, "validation", "A mudança não pode valer a partir de um momento que já passou.");
        }

        // Uma vigência no passado ficaria atrás de uma mudança feita há pouco e não valeria.
        return requested > now ? requested.Value.ToUniversalTime() : now;
    }

    private static async Task<Patient> LockForChangeAsync(
        ZelarDbContext database, Guid userId, Guid patientId, CancellationToken cancellationToken)
    {
        var patient = await PatientAccess.LockAsync(database, userId, patientId, Permission.Edit, cancellationToken);
        await PatientAccess.RequireConsentAsync(database, patientId, cancellationToken);
        return patient;
    }

    private static async Task<PlanItem> FindAsync(
        ZelarDbContext database, Guid patientId, PlanItemKind kind, Guid itemId, uint version, DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        var item = await database.PlanItems
            .Include(item => item.Versions)
            .SingleOrDefaultAsync(
                item => item.Id == itemId && item.PatientId == patientId && item.Kind == kind
                    && item.DeletedAt == null,
                cancellationToken)
            ?? throw ApiError.NotFound();
        return item.Version == version
            ? item
            : throw new ApiError(
                409, "conflict", "Alguém alterou este item antes de você. Confira e tente de novo.",
                PlanQueries.View(item, now));
    }

    /// <summary>O que valeria na vigência escolhida; antes de o item começar, a primeira versão dele.</summary>
    private static PlanItemVersion Previous(PlanItem item, DateTimeOffset effectiveFrom) =>
        PlanRules.InForce(item.Versions, effectiveFrom)
        ?? item.Versions.Where(version => version.SupersededAt is null).MinBy(version => version.EffectiveFrom)!;

    /// <summary>A mudança mais nova vence as agendadas para depois dela.</summary>
    private static IEnumerable<PlanItemVersion> Superseded(
        PlanItem item, DateTimeOffset effectiveFrom, DateTimeOffset now) =>
        item.Versions.Where(version => version.SupersededAt is null
            && version.EffectiveFrom > now && version.EffectiveFrom >= effectiveFrom);

    private static void CheckAllergy(PlanData data, Patient patient)
    {
        if (data is MedicationData && PlanRules.FindAllergy(data.Name, patient.Allergies) is { } allergy)
        {
            throw new ApiError(409, "allergy_match", "A ficha registra uma alergia a este remédio.")
            {
                Extensions = { ["allergy"] = allergy },
            };
        }
    }

    private static string Serialize(PlanData data) => JsonSerializer.Serialize<object>(data, ApiJson.Options);

    private static async Task SaveVersionAsync(
        ZelarDbContext database, Patient patient, PlanItem item, PlanItemVersion? previous, PlanAction action,
        PlanItemStatus status, string? suspendedReason, string data, DateTimeOffset effectiveFrom, Guid userId,
        DateTimeOffset now, CancellationToken cancellationToken)
    {
        var before = previous is null ? null : PlanQueries.Fields(previous);
        foreach (var scheduled in Superseded(item, effectiveFrom, now))
        {
            scheduled.SupersededAt = now;
        }

        var version = new PlanItemVersion
        {
            PlanItemId = item.Id,
            PlanVersion = ++patient.PlanVersion,
            EffectiveFrom = effectiveFrom,
            AnchorDate = AnchorDate(item.Kind, data, previous, effectiveFrom, patient.TimeZone),
            AuthorUserId = userId,
            CreatedAt = now,
            Action = action,
            Status = status,
            SuspendedReason = suspendedReason,
            Data = data,
            PreviousId = previous?.Id,
        };
        database.Add(version);
        // A linha do item muda em toda mudança, e com ela a versão que o cliente devolve.
        if (database.Entry(item).State != EntityState.Added)
        {
            database.Entry(item).Property(entity => entity.DeletedAt).IsModified = true;
        }

        database.AddAudit(
            patient.Id, userId,
            action switch
            {
                PlanAction.Created => "create",
                PlanAction.Changed => "update",
                PlanAction.Suspended => "suspend",
                PlanAction.Reactivated => "reactivate",
                _ => "delete",
            },
            nameof(PlanItem), item.Id, now, before,
            action == PlanAction.Deleted ? null : PlanQueries.Fields(version));
        if (item.Kind == PlanItemKind.Medication)
        {
            await Notifier.MedicationChangedAsync(database, patient.Id, item.Id, cancellationToken);
        }

        await database.SaveChangesAsync(cancellationToken);
    }

    /// <summary>"A cada X horas" conta desde o dia em que este horário passou a valer.</summary>
    private static DateOnly? AnchorDate(
        PlanItemKind kind, string data, PlanItemVersion? previous, DateTimeOffset effectiveFrom, string timeZone)
    {
        if (PlanQueries.Read(kind, data) is not MedicationData { Schedule: Interval interval })
        {
            return null;
        }

        if (previous is not null && previous.EffectiveFrom <= effectiveFrom
            && PlanQueries.Read(kind, previous.Data) is MedicationData { Schedule: Interval before }
            && before == interval)
        {
            return previous.AnchorDate;
        }

        var local = TimeZoneInfo.ConvertTime(effectiveFrom, TimeZoneInfo.FindSystemTimeZoneById(timeZone));
        return DateOnly.FromDateTime(local.DateTime);
    }
}
