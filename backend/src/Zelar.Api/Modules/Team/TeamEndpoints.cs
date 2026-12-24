using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using Zelar.Api.Common;
using Zelar.Api.Data;
using Zelar.Api.Modules.Auth;
using Zelar.Api.Modules.Inbox;
using Zelar.Api.Modules.Patients;
using Zelar.Api.Modules.Shifts;

namespace Zelar.Api.Modules.Team;

public static class TeamEndpoints
{
    public static void MapTeam(this IEndpointRouteBuilder api)
    {
        var patient = api.MapGroup("/patients/{patientId:guid}");
        patient.MapGet("/members", ListMembersAsync).Requires(Permission.View);
        patient.MapPut("/members/{userId:guid}/roles", ChangeRolesAsync).Requires(Permission.Edit);
        patient.MapDelete("/members/{userId:guid}", RemoveAsync).Requires(Permission.Edit);
        patient.MapPost("/leave", LeaveAsync).Requires(Permission.View);
    }

    private static async Task<Member[]> ListMembersAsync(
        Guid patientId, ClaimsPrincipal principal, ZelarDbContext database, CancellationToken cancellationToken)
    {
        var userId = principal.UserId();
        return await (
            from membership in database.Memberships
            where membership.PatientId == patientId && membership.RemovedAt == null
            join user in database.Users on membership.UserId equals user.Id
            orderby membership.JoinedAt, membership.Id
            select new Member(
                user.Id, user.Name, membership.Relation, user.Phone, membership.Roles, user.Id == userId))
            .ToArrayAsync(cancellationToken);
    }

    private static async Task<RemovalResponse> ChangeRolesAsync(
        Guid patientId, Guid userId, RolesRequest request, ClaimsPrincipal principal, ZelarDbContext database,
        TimeProvider clock, CancellationToken cancellationToken)
    {
        var actorId = principal.UserId();
        await using var transaction = await database.Database.BeginTransactionAsync(cancellationToken);
        var patient = await PatientAccess.LockAsync(
            database, actorId, patientId, Permission.Edit, cancellationToken);
        var membership = await FindAsync(database, patientId, userId, cancellationToken);
        if (membership.RemovedAt is not null)
        {
            throw ApiError.NotFound();
        }

        Role[] roles = [.. request.Roles.Distinct().Order()];
        VacatedShift[] vacated = [];
        if (!membership.Roles.Order().SequenceEqual(roles))
        {
            var now = clock.GetUtcNow();
            if (!roles.Contains(Role.Responsible))
            {
                await LoseResponsibilityAsync(database, membership, actorId, now, cancellationToken);
            }

            if (membership.Roles.Contains(Role.Caregiver) && !roles.Contains(Role.Caregiver))
            {
                vacated = await ShiftRules.RemoveCaregiverAsync(
                    database, patient, userId, actorId, now, cancellationToken);
            }

            database.AddAudit(
                patientId, actorId, "update", nameof(Membership), membership.Id, now,
                new { membership.Roles }, new { Roles = roles });
            membership.Roles = roles;
            await database.SaveChangesAsync(cancellationToken);
            await AnnounceAsync(database, membership, roles, actorId, "mudou de papel", now, cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        }

        return new(vacated);
    }

    private static async Task<RemovalResponse> RemoveAsync(
        Guid patientId, Guid userId, ClaimsPrincipal principal, ZelarDbContext database, TimeProvider clock,
        CancellationToken cancellationToken)
    {
        var actorId = principal.UserId();
        if (userId == actorId)
        {
            throw new ApiError(409, "use_leave", "Para sair, use \"Sair do cuidado\".");
        }

        await using var transaction = await database.Database.BeginTransactionAsync(cancellationToken);
        var patient = await PatientAccess.LockAsync(
            database, actorId, patientId, Permission.Edit, cancellationToken);
        var membership = await FindAsync(database, patientId, userId, cancellationToken);
        if (membership.RemovedAt is not null)
        {
            return new([]);
        }

        var vacated = await EndAsync(
            database, patient, membership, actorId, "remove", clock.GetUtcNow(), cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return new(vacated);
    }

    private static async Task<IResult> LeaveAsync(
        Guid patientId, ClaimsPrincipal principal, ZelarDbContext database, TimeProvider clock,
        CancellationToken cancellationToken)
    {
        var userId = principal.UserId();
        await using var transaction = await database.Database.BeginTransactionAsync(cancellationToken);
        var patient = await PatientAccess.LockAsync(
            database, userId, patientId, Permission.View, cancellationToken);
        var membership = await FindAsync(database, patientId, userId, cancellationToken);
        await EndAsync(database, patient, membership, userId, "leave", clock.GetUtcNow(), cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return Results.NoContent();
    }

    private static async Task<VacatedShift[]> EndAsync(
        ZelarDbContext database, Patient patient, Membership membership, Guid actorId, string action,
        DateTimeOffset now, CancellationToken cancellationToken)
    {
        await LoseResponsibilityAsync(database, membership, actorId, now, cancellationToken);
        membership.RemovedAt = now;
        membership.LastRemovedAt = now;
        await ShiftRules.CloseOnRemovalAsync(
            database, membership.PatientId, membership.UserId, now, cancellationToken);
        var vacated = await ShiftRules.RemoveCaregiverAsync(
            database, patient, membership.UserId, actorId, now, cancellationToken);
        database.AddAudit(
            membership.PatientId, actorId, action, nameof(Membership), membership.Id, now,
            new { membership.Roles });
        await database.SaveChangesAsync(cancellationToken);
        await AnnounceAsync(database, membership, [], actorId, "saiu do cuidado", now, cancellationToken);
        return vacated;
    }

    /// <summary>Depois de gravada a mudança, para os avisos valerem para quem ficou.</summary>
    private static async Task AnnounceAsync(
        ZelarDbContext database, Membership membership, Role[] roles, Guid actorId, string what,
        DateTimeOffset now, CancellationToken cancellationToken)
    {
        await Notifier.ResolveLostRolesAsync(
            database, membership.PatientId, membership.UserId, roles, now, cancellationToken);
        await Notifier.FamilyChangedAsync(database, membership, actorId, what, now, cancellationToken);
        await database.SaveChangesAsync(cancellationToken);
    }

    /// <summary>
    /// Chamado com o paciente travado, antes de tirar o vínculo ou o papel de responsável: não deixa o paciente
    /// sem nenhum e cancela os convites cujo código a pessoa tem, para não voltar por eles.
    /// </summary>
    private static async Task LoseResponsibilityAsync(
        ZelarDbContext database, Membership membership, Guid actorId, DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        if (membership.Roles.Contains(Role.Responsible) && !await database.Memberships.AnyAsync(
            other => other.PatientId == membership.PatientId && other.Id != membership.Id
                && other.RemovedAt == null && other.Roles.Contains(Role.Responsible),
            cancellationToken))
        {
            throw new ApiError(
                409, "last_responsible",
                "Sempre precisa haver um familiar responsável. Passe o papel a outra pessoa ou exclua o paciente.");
        }

        var sent = await database.Invitations.Pending()
            .Where(invitation => invitation.PatientId == membership.PatientId
                && invitation.CreatedByUserId == membership.UserId)
            .ToListAsync(cancellationToken);
        sent.ForEach(invitation => database.Cancel(invitation, actorId, now));
    }

    private static async Task<Membership> FindAsync(
        ZelarDbContext database, Guid patientId, Guid userId, CancellationToken cancellationToken) =>
        await database.Memberships.SingleOrDefaultAsync(
            entity => entity.PatientId == patientId && entity.UserId == userId, cancellationToken)
        ?? throw ApiError.NotFound();
}
