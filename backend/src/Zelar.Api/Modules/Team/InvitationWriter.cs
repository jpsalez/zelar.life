using Microsoft.EntityFrameworkCore;
using Zelar.Api.Common;
using Zelar.Api.Data;
using Zelar.Api.Modules.Auth;

namespace Zelar.Api.Modules.Team;

/// <summary>Criar, reenviar e cancelar convites, das telas e do assistente. Tudo trava o paciente.</summary>
public static class InvitationWriter
{
    private static readonly TimeSpan Lifetime = TimeSpan.FromDays(7);

    /// <returns>
    /// O código só existe aqui: o servidor guarda apenas o hash. No reenvio do mesmo id vem o convite já criado, sem
    /// código, porque gerar outro invalidaria o link que a pessoa talvez já tenha.
    /// </returns>
    public static async Task<(Invitation Invitation, string? Code)> CreateAsync(
        ZelarDbContext database, Guid userId, Guid patientId, InvitationRequest request, TimeProvider clock,
        CancellationToken cancellationToken)
    {
        await using var transaction = await database.BeginOrJoinAsync(cancellationToken);
        await PatientAccess.LockAsync(database, userId, patientId, Permission.Edit, cancellationToken);
        if (await database.WasCreatedAsync(
            patientId, userId, nameof(Invitation), request.Id, cancellationToken))
        {
            return (await database.Invitations.SingleOrDefaultAsync(
                invitation => invitation.Id == request.Id && invitation.PatientId == patientId, cancellationToken)
                ?? throw ClientIds.InUse(), null);
        }

        var contact = request.NormalizedContact;
        var isMember = await (
            from membership in database.Memberships
            where membership.PatientId == patientId && membership.RemovedAt == null
            join user in database.Users on membership.UserId equals user.Id
            where user.Email == contact || user.Phone == contact
            select user).AnyAsync(cancellationToken);
        if (isMember)
        {
            throw new ApiError(409, "already_member", "Essa pessoa já faz parte do cuidado.");
        }

        // Lido depois da trava: um envio não pode ficar antes de uma saída já gravada.
        var now = clock.GetUtcNow();
        var previous = await database.Invitations.Pending().SingleOrDefaultAsync(
            invitation => invitation.PatientId == patientId && invitation.Contact == contact, cancellationToken);
        if (previous is not null)
        {
            if (previous.ExpiresAt > now)
            {
                throw new ApiError(409, "invitation_exists", "Já há um convite para esse contato. Reenvie-o.");
            }

            // Gravado antes do novo: só pode haver um convite pendente por contato.
            database.Cancel(previous, userId, now);
            await database.SaveChangesAsync(cancellationToken);
        }

        var invitation = new Invitation
        {
            Id = ClientIds.OrNew(request.Id),
            PatientId = patientId,
            Name = request.Name.Trim(),
            Relation = request.Relation.Trim(),
            Roles = [.. request.Roles.Distinct().Order()],
            Contact = contact,
            CreatedByUserId = userId,
        };
        var code = Send(invitation, userId, now);
        database.Add(invitation);
        database.AddAudit(
            patientId, userId, "create", nameof(Invitation), invitation.Id, now,
            after: new { invitation.Name, invitation.Relation, invitation.Roles });
        await database.SaveNewAsync("PK_Invitations", cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return (invitation, code);
    }

    public static async Task<(Invitation Invitation, string Code)> ResendAsync(
        ZelarDbContext database, Guid userId, Guid patientId, Guid id, TimeProvider clock,
        CancellationToken cancellationToken)
    {
        await using var transaction = await database.BeginOrJoinAsync(cancellationToken);
        await PatientAccess.LockAsync(database, userId, patientId, Permission.Edit, cancellationToken);
        var invitation = await FindAsync(database, patientId, id, cancellationToken);
        if (!invitation.IsUnanswered)
        {
            throw Invalid();
        }

        var now = clock.GetUtcNow();
        var code = Send(invitation, userId, now);
        database.AddAudit(patientId, userId, "resend", nameof(Invitation), id, now);
        await database.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return (invitation, code);
    }

    public static async Task CancelAsync(
        ZelarDbContext database, Guid userId, Guid patientId, Guid id, TimeProvider clock,
        CancellationToken cancellationToken)
    {
        await using var transaction = await database.BeginOrJoinAsync(cancellationToken);
        await PatientAccess.LockAsync(database, userId, patientId, Permission.Edit, cancellationToken);
        var invitation = await FindAsync(database, patientId, id, cancellationToken);
        if (invitation.AcceptedAt is not null || invitation.DeclinedAt is not null)
        {
            throw Invalid();
        }

        if (invitation.CanceledAt is null)
        {
            database.Cancel(invitation, userId, clock.GetUtcNow());
            await database.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        }
    }

    /// <summary>Quem chama trava o paciente e grava.</summary>
    public static void Cancel(this ZelarDbContext database, Invitation invitation, Guid actorId, DateTimeOffset now)
    {
        invitation.CanceledAt = now;
        database.AddAudit(invitation.PatientId, actorId, "cancel", nameof(Invitation), invitation.Id, now);
    }

    public static ApiError Invalid() => new(409, "invitation_invalid", "Este convite não vale mais.");

    /// <summary>Gera um código novo, válido por 7 dias; o anterior deixa de valer.</summary>
    private static string Send(Invitation invitation, Guid userId, DateTimeOffset now)
    {
        var code = Sessions.NewSecret();
        invitation.CodeHash = Sessions.Hash(code);
        invitation.CreatedByUserId = userId;
        invitation.SentAt = now;
        invitation.ExpiresAt = now + Lifetime;
        return code;
    }

    private static async Task<Invitation> FindAsync(
        ZelarDbContext database, Guid patientId, Guid id, CancellationToken cancellationToken) =>
        await database.Invitations.SingleOrDefaultAsync(
            invitation => invitation.Id == id && invitation.PatientId == patientId, cancellationToken)
        ?? throw ApiError.NotFound();
}
