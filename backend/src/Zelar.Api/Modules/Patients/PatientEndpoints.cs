using System.Security.Claims;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Zelar.Api.Common;
using Zelar.Api.Data;
using Zelar.Api.Modules.Auth;
using Zelar.Api.Modules.Plan;
using Zelar.Api.Modules.Team;

namespace Zelar.Api.Modules.Patients;

public static class PatientEndpoints
{
    private const int AuditPageSize = 50;

    public static void MapPatients(this IEndpointRouteBuilder api)
    {
        var patients = api.MapGroup("/patients");
        patients.MapGet("", ListAsync);
        patients.MapPost("", CreateAsync);
        patients.MapGet("/{patientId:guid}/profile", GetProfileAsync).Requires(Permission.View);
        patients.MapPatch("/{patientId:guid}/profile", UpdateProfileAsync).Requires(Permission.Edit);
        patients.MapGet("/{patientId:guid}/audit", GetAuditAsync).Requires(Permission.ManageData);
    }

    /// <summary>Trava a linha até o fim da transação: ficha e consentimento mudam um de cada vez.</summary>
    public static async Task<Patient> LockPatientAsync(
        ZelarDbContext database, Guid patientId, CancellationToken cancellationToken) =>
        (await database.Patients
            .FromSql($"""SELECT *, xmin FROM "Patients" WHERE "Id" = {patientId} FOR NO KEY UPDATE""")
            .ToListAsync(cancellationToken)).SingleOrDefault()
        // Apagado enquanto se esperava a trava.
        ?? throw ApiError.NotFound();

    private static async Task<PatientListItem[]> ListAsync(
        ClaimsPrincipal principal, ZelarDbContext database, CancellationToken cancellationToken)
    {
        var userId = principal.UserId();
        var rows = await (
            from membership in database.Memberships
            where membership.UserId == userId && membership.RemovedAt == null
            join patient in database.Patients on membership.PatientId equals patient.Id
            join consent in database.Consents.Active() on patient.Id equals consent.PatientId into consents
            from consent in consents.DefaultIfEmpty()
            orderby patient.CreatedAt
            select new { patient, membership, consent }).ToListAsync(cancellationToken);
        return [.. rows.Select(row => PatientListItem.From(row.patient, row.membership, row.consent))];
    }

    private static async Task<IResult> CreateAsync(
        NewPatientRequest request, ClaimsPrincipal principal, ZelarDbContext database, TimeProvider clock,
        CancellationToken cancellationToken)
    {
        var userId = principal.UserId();
        var memberships = await database.Memberships
            .Where(membership => membership.UserId == userId && membership.RemovedAt == null)
            .ToListAsync(cancellationToken);
        if (memberships.Count > 0 && !memberships.Any(membership => membership.Roles.Contains(Role.Responsible)))
        {
            throw new ApiError(403, "forbidden", "Só o familiar responsável cadastra um paciente.");
        }

        var now = clock.GetUtcNow();
        var patient = new Patient
        {
            FullName = request.FullName.Trim(),
            Nickname = request.Nickname.Trim(),
            BirthDate = request.BirthDate,
            Street = request.Address.Street.Trim(),
            Complement = request.Address.Complement.Trim(),
            City = request.Address.City.Trim(),
            CreatedAt = now,
            CreatedByUserId = userId,
        };
        if (Validate(patient, [], now) is { Count: > 0 } errors)
        {
            return Results.ValidationProblem(errors);
        }

        var membership = new Membership
        {
            UserId = userId,
            PatientId = patient.Id,
            Roles = [Role.Responsible],
            Relation = "Família",
            JoinedAt = now,
        };
        var consent = ConsentEndpoints.NewConsent(patient, userId, request.Consent, now);
        database.AddRange(patient, membership, consent);
        database.AddAudit(
            patient.Id, userId, "create", nameof(Patient), patient.Id, now,
            after: ProfileResponse.From(patient, [], ""));
        database.AddAudit(
            patient.Id, userId, "create", nameof(Consent), consent.Id, now, after: ConsentResponse.From(consent));
        await database.SaveChangesAsync(cancellationToken);
        return Results.Json(
            PatientListItem.From(patient, membership, consent), statusCode: StatusCodes.Status201Created);
    }

    private static async Task<ProfileResponse> GetProfileAsync(
        Guid patientId, ClaimsPrincipal principal, ZelarDbContext database, TimeProvider clock,
        CancellationToken cancellationToken)
    {
        var userId = principal.UserId();
        var patient = await database.Patients.SingleAsync(patient => patient.Id == patientId, cancellationToken);
        var coverage = await CoverageAsync(database, patientId, cancellationToken);
        var now = clock.GetUtcNow();
        var meals = await PlanQueries.MealsAsync(database, patientId, now, cancellationToken);
        await AuditViewAsync(database, patientId, userId, now, cancellationToken);
        return ProfileResponse.From(patient, coverage, meals);
    }

    private static async Task<IResult> UpdateProfileAsync(
        Guid patientId, ProfileChanges request, ClaimsPrincipal principal, ZelarDbContext database,
        TimeProvider clock, CancellationToken cancellationToken)
    {
        var userId = principal.UserId();
        await using var transaction = await database.Database.BeginTransactionAsync(cancellationToken);
        var patient = await PatientAccess.LockAsync(
            database, userId, patientId, Permission.Edit, cancellationToken);
        var coverage = await CoverageAsync(database, patientId, cancellationToken);
        var now = clock.GetUtcNow();
        var meals = await PlanQueries.MealsAsync(database, patientId, now, cancellationToken);
        var before = ProfileResponse.From(patient, coverage, meals);
        if (patient.Version != request.Version)
        {
            // A ficha vai na resposta, então o acesso é registrado antes de recusar.
            await AuditViewAsync(database, patientId, userId, now, cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            throw new ApiError(
                409, "conflict", "Alguém alterou a ficha antes de você. Confira e tente de novo.", before);
        }

        if (request.ChangesMoreThanAddress)
        {
            await PatientAccess.RequireConsentAsync(database, patientId, cancellationToken);
        }

        Apply(request, patient);
        var windows = request.Coverage is null ? coverage : ToWindows(patientId, request.Coverage);
        if (Validate(patient, windows, now) is { Count: > 0 } errors)
        {
            return Results.ValidationProblem(errors);
        }

        var after = ProfileResponse.From(patient, windows, meals);
        if (JsonSerializer.Serialize(before) == JsonSerializer.Serialize(after))
        {
            await AuditViewAsync(database, patientId, userId, now, cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return Results.Ok(before);
        }

        if (request.Coverage is not null)
        {
            database.RemoveRange(coverage);
            database.AddRange(windows);
        }

        // A cobertura fica em outra tabela: a ficha precisa mudar de versão mesmo assim.
        database.Entry(patient).Property(entity => entity.PlanVersion).IsModified = true;
        // A versão da ficha não entra na auditoria.
        database.AddAudit(
            patientId, userId, "update", nameof(Patient), patientId, now,
            before with { Version = 0 }, after with { Version = 0 });
        await database.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return Results.Ok(after with { Version = patient.Version });
    }

    private static Task AuditViewAsync(
        ZelarDbContext database, Guid patientId, Guid userId, DateTimeOffset at, CancellationToken cancellationToken)
    {
        database.AddAudit(patientId, userId, "view", nameof(Patient), patientId, at);
        return database.SaveChangesAsync(cancellationToken);
    }

    private static async Task<AuditPage> GetAuditAsync(
        Guid patientId, Guid? cursor, ZelarDbContext database, CancellationToken cancellationToken)
    {
        var entries = database.AuditEntries.Where(entry => entry.PatientId == patientId);
        if (cursor is not null)
        {
            var last = await entries.SingleOrDefaultAsync(entry => entry.Id == cursor, cancellationToken)
                ?? throw new ApiError(400, "validation", "Confira os dados enviados.");
            entries = entries.Where(entry => EF.Functions.LessThan(
                ValueTuple.Create(entry.At, entry.Id), ValueTuple.Create(last.At, last.Id)));
        }

        var items = await ReadAuditAsync(database, entries, AuditPageSize + 1, cancellationToken);
        return items.Length > AuditPageSize
            ? new(items[..AuditPageSize], items[AuditPageSize - 1].Id)
            : new(items, null);
    }

    /// <summary>Do mais novo para o mais antigo; sem limite, todos.</summary>
    public static async Task<AuditItem[]> ReadAuditAsync(
        ZelarDbContext database, IQueryable<AuditEntry> entries, int? limit, CancellationToken cancellationToken)
    {
        var query =
            from entry in entries
            join user in database.Users on entry.ActorUserId equals (Guid?)user.Id into actors
            from actor in actors.DefaultIfEmpty()
            orderby entry.At descending, entry.Id descending
            select new { entry, actor!.Name };
        var rows = await (limit is { } count ? query.Take(count) : query).ToListAsync(cancellationToken);
        return [.. rows.Select(row => new AuditItem(
            row.entry.Id, row.entry.ActorUserId, row.Name, row.entry.Via, row.entry.Action, row.entry.EntityType,
            row.entry.EntityId, Parse(row.entry.Before), Parse(row.entry.After), row.entry.At))];
    }

    private static JsonElement? Parse(string? json) =>
        json is null ? null : JsonSerializer.Deserialize<JsonElement>(json);

    public static Task<List<CoverageWindow>> CoverageAsync(
        ZelarDbContext database, Guid patientId, CancellationToken cancellationToken) =>
        database.CoverageWindows
            .Where(window => window.PatientId == patientId)
            .OrderBy(window => window.From).ThenBy(window => window.To)
            .ToListAsync(cancellationToken);

    private static List<CoverageWindow> ToWindows(Guid patientId, CoverageData[] coverage) =>
        [.. coverage
            .Select(window => new CoverageWindow
            {
                PatientId = patientId,
                Days = [.. window.Days.Distinct().Order()],
                From = TimeText.Parse(window.From)!.Value,
                To = TimeText.Parse(window.To)!.Value,
            })
            .OrderBy(window => window.From).ThenBy(window => window.To)];

    private static void Apply(ProfileChanges changes, Patient patient)
    {
        patient.FullName = changes.FullName?.Trim() ?? patient.FullName;
        patient.Nickname = changes.Nickname?.Trim() ?? patient.Nickname;
        patient.BirthDate = changes.BirthDate ?? patient.BirthDate;
        if (changes.Address is { } address)
        {
            patient.Street = address.Street.Trim();
            patient.Complement = address.Complement.Trim();
            patient.City = address.City.Trim();
        }

        if (changes.ChangesHealthPlan)
        {
            patient.HealthPlanName = changes.HealthPlan?.Name.Trim();
            patient.HealthPlanNumber = changes.HealthPlan?.Number.Trim();
        }

        patient.Conditions = changes.Conditions is null ? patient.Conditions : Clean(changes.Conditions);
        patient.Allergies = changes.Allergies is null ? patient.Allergies : Clean(changes.Allergies);
        patient.Mobility = changes.Mobility?.Trim() ?? patient.Mobility;
        patient.Personality = changes.Personality?.Trim() ?? patient.Personality;
        if (changes.Routine?.WakeUp is { } wakeUp)
        {
            patient.WakeUp = TimeText.Parse(wakeUp);
        }

        if (changes.Routine?.Bedtime is { } bedtime)
        {
            patient.Bedtime = TimeText.Parse(bedtime);
        }
    }

    private static string[] Clean(string[] items) =>
        [.. items.Where(item => !string.IsNullOrWhiteSpace(item)).Select(item => item.Trim())];

    private static Dictionary<string, string[]> Validate(
        Patient patient, IEnumerable<CoverageWindow> coverage, DateTimeOffset now)
    {
        var errors = new Dictionary<string, string[]>();
        if (patient.FullName.Length == 0)
        {
            errors["fullName"] = ["Escreva o nome."];
        }

        if (patient.Nickname.Length == 0)
        {
            errors["nickname"] = ["Escreva como a pessoa gosta de ser chamada."];
        }

        var zone = TimeZoneInfo.FindSystemTimeZoneById(patient.TimeZone);
        var today = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(now, zone).DateTime);
        if (patient.BirthDate == default || patient.BirthDate > today)
        {
            errors["birthDate"] = ["Informe a data de nascimento."];
        }

        if (patient.Street.Length == 0 || patient.City.Length == 0)
        {
            errors["address"] = ["O endereço é obrigatório: ele é informado ao 192 numa emergência."];
        }

        if (coverage.Any(window => window.Days.Length == 0 || window.Days.Any(day => day is < 0 or > 6)))
        {
            errors["coverage"] = ["Escolha os dias da semana."];
        }

        return errors;
    }
}
