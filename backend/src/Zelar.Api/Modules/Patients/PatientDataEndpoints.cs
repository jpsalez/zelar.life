using System.Security.Claims;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Zelar.Api.Common;
using Zelar.Api.Data;
using Zelar.Api.Modules.Assistant;
using Zelar.Api.Modules.Auth;
using Zelar.Api.Modules.Emergency;
using Zelar.Api.Modules.Handoff;
using Zelar.Api.Modules.Inbox;
using Zelar.Api.Modules.Plan;
using Zelar.Api.Modules.Records;
using Zelar.Api.Modules.Reports;
using Zelar.Api.Modules.Shifts;
using Zelar.Api.Modules.Shopping;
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

    /// <summary>Apaga os pacientes com o prazo vencido. A falha em um não impede os demais.</summary>
    public static async Task PurgeDueAsync(
        ZelarDbContext database, IFileStore files, DateTimeOffset now, ILogger logger,
        CancellationToken cancellationToken)
    {
        var due = database.Patients.Where(patient => patient.DeleteAt <= now);
        foreach (var patientId in await due.Select(patient => patient.Id).ToListAsync(cancellationToken))
        {
            try
            {
                await PurgeAsync(database, files, due, patientId, cancellationToken);
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                logger.LogError("Falha ao expurgar o paciente {PatientId}", patientId);
            }
        }
    }

    /// <summary>
    /// As linhas saem pela exclusão em cascata: toda tabela nova com dados do paciente precisa dela. Os arquivos saem
    /// antes do commit: se falhar, a próxima rodada tenta de novo.
    /// </summary>
    private static async Task PurgeAsync(
        ZelarDbContext database, IFileStore files, IQueryable<Patient> due, Guid patientId,
        CancellationToken cancellationToken)
    {
        await using var transaction = await database.Database.BeginTransactionAsync(cancellationToken);
        // Apagar confere o prazo de novo, depois de quem o estava desfazendo.
        if (await due.Where(patient => patient.Id == patientId).ExecuteDeleteAsync(cancellationToken) > 0)
        {
            files.DeleteFolder(Photo.FolderOf(patientId));
            await transaction.CommitAsync(cancellationToken);
        }
    }

    private static async Task<IResult> ExportAsync(
        Guid patientId, ClaimsPrincipal principal, ZelarDbContext database, TimeProvider clock,
        HttpResponse response, CancellationToken cancellationToken)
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
        var records = await RecordQueries.ExportAsync(database, userId, patientId, cancellationToken);
        var photos = await RecordQueries.ExportPhotosAsync(database, patientId, cancellationToken);
        var shifts = await ShiftQueries.ExportAsync(database, patientId, now, cancellationToken);
        var shiftSeries = await ScheduleQueries.ExportSeriesAsync(database, patientId, cancellationToken);
        var shiftRequests = await ScheduleQueries.ExportRequestsAsync(database, patientId, cancellationToken);
        var handoffs = await HandoffQueries.ExportAsync(database, userId, patientId, now, cancellationToken);
        var planChangesSeen = await PlanChanges.ExportSeenAsync(database, patientId, cancellationToken);
        var questions = await QuestionRules.ExportAsync(database, patientId, cancellationToken);
        var careSignals = await database.CareSignals
            .Where(signal => signal.PatientId == patientId)
            .OrderBy(signal => signal.Id)
            .ToArrayAsync(cancellationToken);
        var notices = await InboxQueries.ExportAsync(database, patientId, cancellationToken);
        var emergencies = await EmergencyQueries.ExportAsync(database, patientId, cancellationToken);
        var conversation = await AssistantQueries.ExportAsync(database, patientId, userId, cancellationToken);
        var proposals = await AssistantQueries.ExportProposalsAsync(database, patientId, userId, cancellationToken);
        var facts = await database.PatientFacts
            .Where(fact => fact.PatientId == patientId)
            .OrderBy(fact => fact.CreatedAt).ThenBy(fact => fact.Id)
            .Select(fact => new ExportedFact(
                fact.Id, fact.Text, fact.AuthorUserId, fact.CreatedAt, fact.ReplacedById, fact.DeletedAt))
            .ToArrayAsync(cancellationToken);
        var accounts = await AccountRules.ListAsync(database, patientId, null, null, null, cancellationToken);
        var reports = await ReportQueries.ExportAsync(database, patientId, cancellationToken);
        var supplies = await ShoppingQueries.ExportAsync(database, patientId, cancellationToken);
        var actions = await AssistantQueries.ActionsAsync(database, patientId, null, null, cancellationToken);
        var audit = await PatientEndpoints.ReadAuditAsync(
            database, database.AuditEntries.Where(entry => entry.PatientId == patientId), null, cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        var export = new PatientExport(
            now, ProfileResponse.From(patient, coverage, meals), [.. consents.Select(ExportedConsent.From)], members,
            [.. invitations.Select(invitation => ExportedInvitation.From(
                invitation, invitation.AcceptedByUserId is { } acceptedBy && leftUserIds.Contains(acceptedBy)))],
            plan, records, photos, shifts, shiftSeries, shiftRequests, handoffs, planChangesSeen, questions,
            careSignals, notices, emergencies, conversation, proposals, facts, accounts, reports, supplies,
            actions, audit);
        // Dado de saúde não fica em cache.
        response.Headers.CacheControl = "private, no-store";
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
