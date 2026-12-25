using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using Zelar.Api.Common;
using Zelar.Api.Data;
using Zelar.Api.Modules.Auth;

namespace Zelar.Api.Modules.Plan;

/// <summary>Valem sem consentimento ativo, porque são usados na emergência.</summary>
public static class ContactEndpoints
{
    public static void MapContacts(this IEndpointRouteBuilder api)
    {
        var contacts = api.MapGroup("/patients/{patientId:guid}/contacts").Requires(Permission.Edit);
        contacts.MapPost("", CreateAsync);
        contacts.MapPut("/{contactId:guid}", UpdateAsync);
        contacts.MapDelete("/{contactId:guid}", DeleteAsync);
    }

    private static async Task<IResult> CreateAsync(
        Guid patientId, ContactData request, ClaimsPrincipal principal, ZelarDbContext database, TimeProvider clock,
        CancellationToken cancellationToken)
    {
        var userId = principal.UserId();
        await using var transaction = await database.Database.BeginTransactionAsync(cancellationToken);
        await PatientAccess.LockAsync(database, userId, patientId, Permission.Edit, cancellationToken);
        if (await database.WasCreatedAsync(
            patientId, userId, nameof(Contact), request.Id, cancellationToken))
        {
            var existing = await database.Contacts.SingleOrDefaultAsync(
                contact => contact.Id == request.Id && contact.PatientId == patientId, cancellationToken)
                ?? throw ClientIds.InUse();
            return Results.Json(ContactResponse.From(existing), statusCode: StatusCodes.Status201Created);
        }

        var contact = new Contact
        {
            Id = ClientIds.OrNew(request.Id),
            PatientId = patientId,
            Kind = request.Kind,
            Name = request.Name.Trim(),
            Phone = request.Phone.Trim(),
            Note = Note(request.Note),
        };
        database.Add(contact);
        database.AddAudit(
            patientId, userId, "create", nameof(Contact), contact.Id, clock.GetUtcNow(),
            after: ContactResponse.From(contact));
        await database.SaveNewAsync("PK_Contacts", cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return Results.Json(ContactResponse.From(contact), statusCode: StatusCodes.Status201Created);
    }

    private static async Task<ContactResponse> UpdateAsync(
        Guid patientId, Guid contactId, ContactChange request, ClaimsPrincipal principal, ZelarDbContext database,
        TimeProvider clock, CancellationToken cancellationToken)
    {
        var userId = principal.UserId();
        await using var transaction = await database.Database.BeginTransactionAsync(cancellationToken);
        await PatientAccess.LockAsync(database, userId, patientId, Permission.Edit, cancellationToken);
        var contact = await FindAsync(database, patientId, contactId, request.Version, cancellationToken);
        var before = ContactResponse.From(contact);
        contact.Kind = request.Kind;
        contact.Name = request.Name.Trim();
        contact.Phone = request.Phone.Trim();
        contact.Note = Note(request.Note);
        if (ContactResponse.From(contact) == before)
        {
            return before;
        }

        // A versão do contato não entra na auditoria.
        database.AddAudit(
            patientId, userId, "update", nameof(Contact), contactId, clock.GetUtcNow(),
            before with { Version = 0 }, ContactResponse.From(contact) with { Version = 0 });
        await database.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return ContactResponse.From(contact);
    }

    private static async Task<IResult> DeleteAsync(
        Guid patientId, Guid contactId, uint version, ClaimsPrincipal principal, ZelarDbContext database,
        TimeProvider clock, CancellationToken cancellationToken)
    {
        var userId = principal.UserId();
        await using var transaction = await database.Database.BeginTransactionAsync(cancellationToken);
        await PatientAccess.LockAsync(database, userId, patientId, Permission.Edit, cancellationToken);
        var contact = await FindAsync(database, patientId, contactId, version, cancellationToken);
        database.Remove(contact);
        database.AddAudit(
            patientId, userId, "delete", nameof(Contact), contactId, clock.GetUtcNow(),
            before: ContactResponse.From(contact));
        await database.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return Results.NoContent();
    }

    private static async Task<Contact> FindAsync(
        ZelarDbContext database, Guid patientId, Guid contactId, uint version, CancellationToken cancellationToken)
    {
        var contact = await database.Contacts.SingleOrDefaultAsync(
            contact => contact.Id == contactId && contact.PatientId == patientId, cancellationToken)
            ?? throw ApiError.NotFound();
        return contact.Version == version
            ? contact
            : throw new ApiError(
                409, "conflict", "Alguém alterou este contato antes de você. Confira e tente de novo.",
                ContactResponse.From(contact));
    }

    private static string? Note(string? note) => string.IsNullOrWhiteSpace(note) ? null : note.Trim();
}
