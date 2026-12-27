using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using Zelar.Api.Common;
using Zelar.Api.Data;
using Zelar.Api.Modules.Auth;
using Zelar.Api.Modules.Patients;
using Zelar.Api.Modules.Shifts;
using Zelar.Api.Modules.Team;

namespace Zelar.Api.Modules.Assistant;

public record NewFact(Guid Id, [property: Required, StringLength(FactRules.MaxLength)] string Text);

public record FactChange([property: Required, StringLength(FactRules.MaxLength)] string Text, uint Version);

public record FactResponse(
    Guid Id, string Text, string By, AuditVia Via, DateTimeOffset CreatedAt, uint Version, bool CanEdit);

public static class FactEndpoints
{
    public static void MapFacts(this IEndpointRouteBuilder api)
    {
        var facts = api.MapGroup("/patients/{patientId:guid}/facts");
        facts.MapGet("", GetAsync).Requires(Permission.View);
        facts.MapPost("", PostAsync).Requires(Permission.RecordCare);
        facts.MapPut("/{factId:guid}", PutAsync).Requires(Permission.RecordCare);
        facts.MapDelete("/{factId:guid}", DeleteAsync).Requires(Permission.RecordCare);
    }

    /// <summary>É parte da ficha: a leitura fica na auditoria.</summary>
    private static async Task<FactResponse[]> GetAsync(
        Guid patientId, ClaimsPrincipal principal, ZelarDbContext database, TimeProvider clock,
        CancellationToken cancellationToken)
    {
        var userId = principal.UserId();
        var facts = await FactRules.Current(database, patientId)
            .AsNoTracking()
            .OrderByDescending(fact => fact.CreatedAt).ThenByDescending(fact => fact.Id)
            .ToListAsync(cancellationToken);
        var responses = await ResponsesAsync(database, userId, patientId, facts, cancellationToken);
        database.AddAudit(patientId, userId, "view", nameof(Patient), patientId, clock.GetUtcNow());
        await database.SaveChangesAsync(cancellationToken);
        return responses;
    }

    private static async Task<FactResponse> PostAsync(
        Guid patientId, NewFact request, ClaimsPrincipal principal, ZelarDbContext database, TimeProvider clock,
        CancellationToken cancellationToken)
    {
        var (userId, id) = (principal.UserId(), ClientIds.OrNew(request.Id));
        await using var transaction = await database.Database.BeginTransactionAsync(cancellationToken);
        var patient = await PatientAccess.LockAsync(
            database, userId, patientId, Permission.RecordCare, cancellationToken);
        var fact = await database.WasCreatedAsync(patientId, userId, nameof(PatientFact), id, cancellationToken)
            ? await FactRules.FindAsync(database, patientId, id, cancellationToken)
            : await FactRules.FindSameAsync(database, patientId, request.Text, cancellationToken);
        if (fact is null)
        {
            var now = clock.GetUtcNow();
            var roles = await PatientAccess.RolesAsync(database, userId, patientId, cancellationToken);
            fact = await FactRules.AddAsync(
                database, patient, userId, roles, id, request.Text, AuditVia.Form, replaces: null, now,
                cancellationToken);
            database.AddAudit(
                patientId, userId, "create", nameof(PatientFact), id, now, after: new { fact.Text });
            await database.SaveNewAsync("PK_PatientFacts", cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        }

        return (await ResponsesAsync(database, userId, patientId, [fact], cancellationToken))[0];
    }

    private static async Task<FactResponse> PutAsync(
        Guid patientId, Guid factId, FactChange request, ClaimsPrincipal principal, ZelarDbContext database,
        TimeProvider clock, CancellationToken cancellationToken)
    {
        var userId = principal.UserId();
        await using var transaction = await database.Database.BeginTransactionAsync(cancellationToken);
        var patient = await PatientAccess.LockAsync(
            database, userId, patientId, Permission.RecordCare, cancellationToken);
        var fact = await FactRules.FindAsync(database, patientId, factId, cancellationToken);
        var roles = await PatientAccess.RolesAsync(database, userId, patientId, cancellationToken);
        FactRules.CheckCanChange(fact, userId, roles);
        var text = await FactRules.CheckAsync(database, patient, request.Text, cancellationToken);
        if (text != fact.Text)
        {
            if (request.Version != fact.Version)
            {
                throw new ApiError(
                    409, "conflict", "Alguém alterou este texto antes de você. Confira e tente de novo.",
                    (await ResponsesAsync(database, userId, patientId, [fact], cancellationToken))[0]);
            }

            var before = new { fact.Text };
            fact.Text = text;
            database.Update(fact);
            database.AddAudit(
                patientId, userId, "update", nameof(PatientFact), factId, clock.GetUtcNow(), before,
                new { fact.Text });
            await database.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        }

        return (await ResponsesAsync(database, userId, patientId, [fact], cancellationToken))[0];
    }

    /// <summary>Exclusão lógica, mesmo sem consentimento; repetir não muda nada.</summary>
    private static async Task<IResult> DeleteAsync(
        Guid patientId, Guid factId, ClaimsPrincipal principal, ZelarDbContext database, TimeProvider clock,
        CancellationToken cancellationToken)
    {
        var userId = principal.UserId();
        await using var transaction = await database.Database.BeginTransactionAsync(cancellationToken);
        await PatientAccess.LockAsync(database, userId, patientId, Permission.RecordCare, cancellationToken);
        var fact = await database.PatientFacts.SingleOrDefaultAsync(
            fact => fact.Id == factId && fact.PatientId == patientId, cancellationToken)
            ?? throw ApiError.NotFound();
        FactRules.CheckCanChange(
            fact, userId, await PatientAccess.RolesAsync(database, userId, patientId, cancellationToken));
        if (fact.DeletedAt is null)
        {
            var now = clock.GetUtcNow();
            fact.DeletedAt = now;
            database.AddAudit(patientId, userId, "delete", nameof(PatientFact), factId, now, new { fact.Text });
            await database.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        }

        return Results.NoContent();
    }

    private static async Task<FactResponse[]> ResponsesAsync(
        ZelarDbContext database, Guid viewerId, Guid patientId, IReadOnlyCollection<PatientFact> facts,
        CancellationToken cancellationToken)
    {
        var roles = await PatientAccess.RolesAsync(database, viewerId, patientId, cancellationToken);
        var authors = facts.Select(fact => fact.AuthorUserId).Distinct().ToList();
        var names = await database.Users.Where(user => authors.Contains(user.Id))
            .ToDictionaryAsync(user => user.Id, user => ShiftCaregiver.FirstName(user.Name), cancellationToken);
        return
        [
            .. facts.Select(fact => new FactResponse(
                fact.Id, fact.Text, names[fact.AuthorUserId], fact.Via, fact.CreatedAt, fact.Version,
                FactRules.CanChange(fact, viewerId, roles))),
        ];
    }
}
