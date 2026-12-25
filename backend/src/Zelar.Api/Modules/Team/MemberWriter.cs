using Microsoft.EntityFrameworkCore;
using Zelar.Api.Common;
using Zelar.Api.Data;
using Zelar.Api.Modules.Inbox;
using Zelar.Api.Modules.Patients;
using Zelar.Api.Modules.Reports;
using Zelar.Api.Modules.Shifts;
using Zelar.Api.Modules.Shopping;

namespace Zelar.Api.Modules.Team;

/// <summary>Mudar papéis, remover e sair, das telas e do assistente. Tudo trava o paciente.</summary>
public static class MemberWriter
{
    /// <returns>Os turnos que ficaram sem ninguém.</returns>
    public static async Task<VacatedShift[]> ChangeRolesAsync(
        ZelarDbContext database, Guid actorId, Guid patientId, Guid userId, Role[] requested, TimeProvider clock,
        CancellationToken cancellationToken)
    {
        await using var transaction = await database.BeginOrJoinAsync(cancellationToken);
        var patient = await PatientAccess.LockAsync(
            database, actorId, patientId, Permission.Edit, cancellationToken);
        var membership = await FindAsync(database, patientId, userId, cancellationToken);
        if (membership.RemovedAt is not null)
        {
            throw ApiError.NotFound();
        }

        // Lido depois da trava, como em toda mudança aqui: um convite não pode ficar antes de uma saída anterior.
        var now = clock.GetUtcNow();
        Role[] roles = [.. requested.Distinct().Order()];
        VacatedShift[] vacated = [];
        if (!membership.Roles.Order().SequenceEqual(roles))
        {
            if (!roles.Contains(Role.Responsible))
            {
                await LoseResponsibilityAsync(database, membership, actorId, now, cancellationToken);
            }

            if (membership.Roles.Contains(Role.Caregiver) && !roles.Contains(Role.Caregiver))
            {
                vacated = await ShiftRules.RemoveCaregiverAsync(
                    database, patient, userId, actorId, now, cancellationToken);
            }

            await ReportLinks.RevokeLostAsync(
                database, patientId, userId, roles, actorId, now, cancellationToken);
            database.AddAudit(
                patientId, actorId, "update", nameof(Membership), membership.Id, now,
                new { membership.Roles }, new { Roles = roles });
            membership.Roles = roles;
            await database.SaveChangesAsync(cancellationToken);
            await AnnounceAsync(database, membership, roles, actorId, "mudou de papel", now, cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        }

        return vacated;
    }

    /// <summary>Remover quem já saiu não muda nada.</summary>
    public static async Task<VacatedShift[]> RemoveAsync(
        ZelarDbContext database, Guid actorId, Guid patientId, Guid userId, TimeProvider clock,
        CancellationToken cancellationToken)
    {
        if (userId == actorId)
        {
            throw new ApiError(409, "use_leave", "Para sair, use \"Sair do cuidado\".");
        }

        await using var transaction = await database.BeginOrJoinAsync(cancellationToken);
        var patient = await PatientAccess.LockAsync(
            database, actorId, patientId, Permission.Edit, cancellationToken);
        var membership = await FindAsync(database, patientId, userId, cancellationToken);
        if (membership.RemovedAt is not null)
        {
            return [];
        }

        var vacated = await EndAsync(
            database, patient, membership, actorId, "remove", clock.GetUtcNow(), cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return vacated;
    }

    public static async Task LeaveAsync(
        ZelarDbContext database, Guid userId, Guid patientId, TimeProvider clock,
        CancellationToken cancellationToken)
    {
        await using var transaction = await database.BeginOrJoinAsync(cancellationToken);
        var patient = await PatientAccess.LockAsync(
            database, userId, patientId, Permission.View, cancellationToken);
        var membership = await FindAsync(database, patientId, userId, cancellationToken);
        await EndAsync(database, patient, membership, userId, "leave", clock.GetUtcNow(), cancellationToken);
        await transaction.CommitAsync(cancellationToken);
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
        await ShoppingRules.ReleaseAllAsync(
            database, membership.PatientId, membership.UserId, actorId, now, cancellationToken);
        await ReportLinks.RevokeLostAsync(
            database, membership.PatientId, membership.UserId, [], actorId, now, cancellationToken);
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
