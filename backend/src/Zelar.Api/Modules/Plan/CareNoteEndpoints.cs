using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using Zelar.Api.Common;
using Zelar.Api.Data;
using Zelar.Api.Modules.Auth;

namespace Zelar.Api.Modules.Plan;

/// <summary>Restrições e "o que fazer se...". São dado de saúde: toda escrita exige o consentimento.</summary>
public static class CareNoteEndpoints
{
    public static void MapCareNotes(this IEndpointRouteBuilder api)
    {
        var notes = api.MapGroup("/patients/{patientId:guid}/plan/care-notes").Requires(Permission.Edit);
        notes.MapPost("", CreateAsync);
        notes.MapPut("/{noteId:guid}", UpdateAsync);
        notes.MapDelete("/{noteId:guid}", DeleteAsync);
    }

    private static async Task<IResult> CreateAsync(
        Guid patientId, CareNoteData request, ClaimsPrincipal principal, ZelarDbContext database, TimeProvider clock,
        CancellationToken cancellationToken)
    {
        var userId = principal.UserId();
        await using var transaction = await database.Database.BeginTransactionAsync(cancellationToken);
        await LockAsync(database, userId, patientId, cancellationToken);
        if (await database.WasCreatedAsync(patientId, userId, nameof(CareNote), request.Id, cancellationToken))
        {
            var existing = await database.CareNotes.SingleOrDefaultAsync(
                note => note.Id == request.Id && note.PatientId == patientId, cancellationToken)
                ?? throw ClientIds.InUse();
            return Results.Json(CareNoteResponse.From(existing), statusCode: StatusCodes.Status201Created);
        }

        var note = new CareNote
        {
            Id = ClientIds.OrNew(request.Id),
            PatientId = patientId,
            Kind = request.Kind,
            Title = request.Title.Trim(),
            Text = request.Text.Trim(),
        };
        database.Add(note);
        database.AddAudit(
            patientId, userId, "create", nameof(CareNote), note.Id, clock.GetUtcNow(),
            after: CareNoteResponse.From(note));
        await database.SaveNewAsync("PK_CareNotes", cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return Results.Json(CareNoteResponse.From(note), statusCode: StatusCodes.Status201Created);
    }

    private static async Task<CareNoteResponse> UpdateAsync(
        Guid patientId, Guid noteId, CareNoteChange request, ClaimsPrincipal principal, ZelarDbContext database,
        TimeProvider clock, CancellationToken cancellationToken)
    {
        var userId = principal.UserId();
        await using var transaction = await database.Database.BeginTransactionAsync(cancellationToken);
        await LockAsync(database, userId, patientId, cancellationToken);
        var note = await FindAsync(database, patientId, noteId, request.Version, cancellationToken);
        var before = CareNoteResponse.From(note);
        note.Kind = request.Kind;
        note.Title = request.Title.Trim();
        note.Text = request.Text.Trim();
        if (CareNoteResponse.From(note) == before)
        {
            return before;
        }

        // A versão não entra na auditoria.
        database.AddAudit(
            patientId, userId, "update", nameof(CareNote), noteId, clock.GetUtcNow(),
            before with { Version = 0 }, CareNoteResponse.From(note) with { Version = 0 });
        await database.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return CareNoteResponse.From(note);
    }

    private static async Task<IResult> DeleteAsync(
        Guid patientId, Guid noteId, uint version, ClaimsPrincipal principal, ZelarDbContext database,
        TimeProvider clock, CancellationToken cancellationToken)
    {
        var userId = principal.UserId();
        await using var transaction = await database.Database.BeginTransactionAsync(cancellationToken);
        await LockAsync(database, userId, patientId, cancellationToken);
        var note = await FindAsync(database, patientId, noteId, version, cancellationToken);
        database.Remove(note);
        database.AddAudit(
            patientId, userId, "delete", nameof(CareNote), noteId, clock.GetUtcNow(),
            before: CareNoteResponse.From(note));
        await database.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return Results.NoContent();
    }

    private static async Task LockAsync(
        ZelarDbContext database, Guid userId, Guid patientId, CancellationToken cancellationToken)
    {
        await PatientAccess.LockAsync(database, userId, patientId, Permission.Edit, cancellationToken);
        await PatientAccess.RequireConsentAsync(database, patientId, cancellationToken);
    }

    private static async Task<CareNote> FindAsync(
        ZelarDbContext database, Guid patientId, Guid noteId, uint version, CancellationToken cancellationToken)
    {
        var note = await database.CareNotes.SingleOrDefaultAsync(
            note => note.Id == noteId && note.PatientId == patientId, cancellationToken)
            ?? throw ApiError.NotFound();
        return note.Version == version
            ? note
            : throw new ApiError(
                409, "conflict", "Alguém alterou este cuidado antes de você. Confira e tente de novo.",
                CareNoteResponse.From(note));
    }
}
