using System.Security.Claims;
using Zelar.Api.Common;
using Zelar.Api.Data;
using Zelar.Api.Modules.Auth;
using Zelar.Api.Modules.Records;
using Zelar.Api.Modules.Reports;

namespace Zelar.Api.Modules.Patients;

/// <summary>Nada é sobrescrito: cada escolha nova é um novo consentimento.</summary>
public static class ConsentEndpoints
{
    public static void MapConsents(this IEndpointRouteBuilder api)
    {
        var consent = api.MapGroup("/patients/{patientId:guid}/consent").Requires(Permission.ManageData);
        consent.MapGet("", GetAsync);
        consent.MapPost("", GiveAsync);
        consent.MapPatch("", ChangeAsync);
        consent.MapPost("/revoke", RevokeAsync);
    }

    public static Consent NewConsent(Patient patient, Guid userId, ConsentInput input, DateTimeOffset now) => new()
    {
        PatientId = patient.Id,
        GivenAs = input.GivenAs,
        GivenByUserId = userId,
        GivenByName = input.GivenByName.Trim(),
        OnBehalfOf = patient.Nickname,
        GivenAt = now,
        AiProcessing = input.AiProcessing,
        Photos = input.Photos,
    };

    private static async Task<IResult> GetAsync(
        Guid patientId, ZelarDbContext database, CancellationToken cancellationToken)
    {
        var consent = await PatientAccess.FindConsentAsync(database, patientId, cancellationToken);
        return consent is null ? Results.NoContent() : Results.Ok(ConsentResponse.From(consent));
    }

    private static async Task<IResult> GiveAsync(
        Guid patientId, ConsentInput request, ClaimsPrincipal principal, ZelarDbContext database,
        IFileStore files, TimeProvider clock, CancellationToken cancellationToken)
    {
        var userId = principal.UserId();
        await using var transaction = await database.Database.BeginTransactionAsync(cancellationToken);
        var patient = await PatientAccess.LockAsync(
            database, userId, patientId, Permission.ManageData, cancellationToken);
        var current = await PatientAccess.FindConsentAsync(database, patientId, cancellationToken);
        var next = NewConsent(patient, userId, request, clock.GetUtcNow());
        var saved = await ReplaceAsync(database, files, current, next, cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return Results.Json(ConsentResponse.From(saved), statusCode: StatusCodes.Status201Created);
    }

    private static async Task<ConsentResponse> ChangeAsync(
        Guid patientId, ConsentChoices request, ClaimsPrincipal principal, ZelarDbContext database,
        IFileStore files, TimeProvider clock, CancellationToken cancellationToken)
    {
        var userId = principal.UserId();
        await using var transaction = await database.Database.BeginTransactionAsync(cancellationToken);
        await PatientAccess.LockAsync(database, userId, patientId, Permission.ManageData, cancellationToken);
        var current = await PatientAccess.RequireConsentAsync(database, patientId, cancellationToken);
        var next = new Consent
        {
            PatientId = patientId,
            GivenAs = current.GivenAs,
            GivenByUserId = userId,
            GivenByName = current.GivenByName,
            OnBehalfOf = current.OnBehalfOf,
            GivenAt = clock.GetUtcNow(),
            AiProcessing = request.AiProcessing,
            Photos = request.Photos,
        };
        var saved = await ReplaceAsync(database, files, current, next, cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return ConsentResponse.From(saved);
    }

    private static async Task<IResult> RevokeAsync(
        Guid patientId, ClaimsPrincipal principal, ZelarDbContext database, TimeProvider clock,
        CancellationToken cancellationToken)
    {
        var userId = principal.UserId();
        await using var transaction = await database.Database.BeginTransactionAsync(cancellationToken);
        await PatientAccess.LockAsync(database, userId, patientId, Permission.ManageData, cancellationToken);
        var current = await PatientAccess.FindConsentAsync(database, patientId, cancellationToken);
        if (current is not null)
        {
            var now = clock.GetUtcNow();
            current.RevokedAt = now;
            current.RevokedByUserId = userId;
            database.AddAudit(patientId, userId, "revoke", nameof(Consent), current.Id, now);
            await ReportLinks.RevokeOfPatientAsync(database, patientId, userId, now, cancellationToken);
            await database.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        }

        return Results.NoContent();
    }

    /// <summary>Repetir a mesma escolha devolve a que já vale. Sem Fotos, as fotos enviadas são apagadas.</summary>
    private static async Task<Consent> ReplaceAsync(
        ZelarDbContext database, IFileStore files, Consent? current, Consent next,
        CancellationToken cancellationToken)
    {
        if (current is not null)
        {
            if ((current.GivenAs, current.GivenByName, current.AiProcessing, current.Photos)
                == (next.GivenAs, next.GivenByName, next.AiProcessing, next.Photos))
            {
                return current;
            }

            // Gravado antes do novo: só pode haver um consentimento ativo.
            current.SupersededAt = next.GivenAt;
            await database.SaveChangesAsync(cancellationToken);
        }

        database.Add(next);
        database.AddAudit(
            next.PatientId, next.GivenByUserId, "create", nameof(Consent), next.Id, next.GivenAt,
            current is null ? null : ConsentResponse.From(current), ConsentResponse.From(next));
        await database.SaveChangesAsync(cancellationToken);
        if (!next.Photos)
        {
            await PhotoRules.DeleteAllAsync(database, files, next.PatientId, next.GivenAt, cancellationToken);
        }

        return next;
    }
}
