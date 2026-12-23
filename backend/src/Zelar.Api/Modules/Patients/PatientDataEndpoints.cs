using System.Security.Claims;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Zelar.Api.Common;
using Zelar.Api.Data;
using Zelar.Api.Modules.Auth;
using Zelar.Api.Modules.Plan;
using Zelar.Api.Modules.Records;
using Zelar.Api.Modules.Team;

namespace Zelar.Api.Modules.Patients;

/// <summary>Exportar e excluir. Durante o prazo da exclusão, o paciente continua funcionando normalmente.</summary>
public static class PatientDataEndpoints
{
    private static readonly TimeSpan DeletionDelay = TimeSpan.FromDays(7);

    public static void MapPatientData(this IEndpointRouteBuilder api)
    {
        var patient = api.MapGroup("/patients/{patientId:guid}").Requires(Permission.ManageData);
        patient.MapGet("/export", ExportAsync);
        patient.MapPost("/deletion", RequestDeletionAsync);
        patient.MapDelete("/deletion", UndoDeletionAsync);
    }

    /// <summary>
    /// Apaga os pacientes com o prazo vencido. O resto sai junto pela exclusão em cascata: toda tabela nova com
    /// dados do paciente precisa dela. Arquivos (tarefa 2.5) não saem assim e têm de ser apagados aqui, antes.
    /// </summary>
    public static Task PurgeDueAsync(
        ZelarDbContext database, DateTimeOffset now, CancellationToken cancellationToken) =>
        database.Patients.Where(patient => patient.DeleteAt <= now).ExecuteDeleteAsync(cancellationToken);

    private static async Task<IResult> ExportAsync(
        Guid patientId, ClaimsPrincipal principal, ZelarDbContext database, TimeProvider clock,
        CancellationToken cancellationToken)
    {
        var userId = principal.UserId();
        await using var transaction = await database.Database.BeginTransactionAsync(cancellationToken);
        var patient = await PatientAccess.LockAsync(
            database, userId, patientId, Permission.ManageData, cancellationToken);
        var now = clock.GetUtcNow();
        database.AddAudit(patientId, userId, "export", nameof(Patient), patientId, now);
        await database.SaveChangesAsync(cancellationToken);

        var coverage = await PatientEndpoints.CoverageAsync(database, patientId, cancellationToken);
        var consents = await database.Consents
            .Where(consent => consent.PatientId == patientId)
            .OrderBy(consent => consent.Id)
            .ToListAsync(cancellationToken);
        var members = await (
            from membership in database.Memberships
            where membership.PatientId == patientId
            join user in database.Users on membership.UserId equals user.Id
            orderby membership.JoinedAt, membership.Id
            // O contato de quem saiu do cuidado deixa de aparecer, aqui e no convite que a pessoa aceitou.
            select new ExportedMember(
                user.Name, membership.Relation, membership.RemovedAt == null ? user.Phone : null, membership.Roles,
                membership.JoinedAt, membership.RemovedAt))
            .ToArrayAsync(cancellationToken);
        var invitations = await database.Invitations
            .Where(invitation => invitation.PatientId == patientId)
            .OrderBy(invitation => invitation.Id)
            .ToListAsync(cancellationToken);
        var leftUserIds = await database.Memberships
            .Where(membership => membership.PatientId == patientId && membership.RemovedAt != null)
            .Select(membership => membership.UserId)
            .ToListAsync(cancellationToken);
        var meals = await PlanQueries.MealsAsync(database, patientId, now, cancellationToken);
        var plan = await PlanQueries.ExportAsync(database, patient, cancellationToken);
        var records = await RecordQueries.ExportAsync(database, patientId, cancellationToken);
        var audit = await PatientEndpoints.ReadAuditAsync(
            database, database.AuditEntries.Where(entry => entry.PatientId == patientId), null, cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        var export = new PatientExport(
            now, ProfileResponse.From(patient, coverage, meals), [.. consents.Select(ExportedConsent.From)], members,
            [.. invitations.Select(invitation => ExportedInvitation.From(
                invitation, invitation.AcceptedByUserId is { } acceptedBy && leftUserIds.Contains(acceptedBy)))],
            plan, records, audit);
        return Results.File(
            JsonSerializer.SerializeToUtf8Bytes(export, ApiJson.Options), "application/json", "dados-paciente.json");
    }

    private static async Task<IResult> RequestDeletionAsync(
        Guid patientId, DeletionRequest request, ClaimsPrincipal principal, ZelarDbContext database,
        TimeProvider clock, CancellationToken cancellationToken)
    {
        var userId = principal.UserId();
        await using var transaction = await database.Database.BeginTransactionAsync(cancellationToken);
        var patient = await PatientAccess.LockAsync(
            database, userId, patientId, Permission.ManageData, cancellationToken);
        if (request.Confirmation.Trim() != patient.Nickname)
        {
            return Results.ValidationProblem(new Dictionary<string, string[]>
            {
                ["confirmation"] = ["Digite o nome como está no cadastro."],
            });
        }

        // Repetir o pedido não adia o prazo.
        if (patient.DeleteAt is null)
        {
            var now = clock.GetUtcNow();
            patient.DeleteAt = now + DeletionDelay;
            database.AddAudit(
                patientId, userId, "request_deletion", nameof(Patient), patientId, now,
                after: new { patient.DeleteAt });
            await database.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        }

        return Results.Ok(new DeletionResponse(patient.DeleteAt.Value));
    }

    private static async Task<IResult> UndoDeletionAsync(
        Guid patientId, ClaimsPrincipal principal, ZelarDbContext database, TimeProvider clock,
        CancellationToken cancellationToken)
    {
        var userId = principal.UserId();
        await using var transaction = await database.Database.BeginTransactionAsync(cancellationToken);
        var patient = await PatientAccess.LockAsync(
            database, userId, patientId, Permission.ManageData, cancellationToken);
        if (patient.DeleteAt is not null)
        {
            var now = clock.GetUtcNow();
            if (patient.DeleteAt <= now)
            {
                throw new ApiError(409, "deletion_due", "O prazo para desfazer acabou.");
            }

            database.AddAudit(
                patientId, userId, "cancel_deletion", nameof(Patient), patientId, now,
                before: new { patient.DeleteAt });
            patient.DeleteAt = null;
            await database.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        }

        return Results.NoContent();
    }
}
