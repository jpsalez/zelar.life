using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using Zelar.Api.Common;
using Zelar.Api.Data;
using Zelar.Api.Modules.Auth;
using Zelar.Api.Modules.Inbox;
using Zelar.Api.Modules.Patients;

namespace Zelar.Api.Modules.Team;

/// <summary>O convite vale só pelo código do link. Toda mudança nele trava antes o paciente.</summary>
public static class InvitationEndpoints
{
    private static readonly TimeSpan Lifetime = TimeSpan.FromDays(7);

    public static void MapInvitations(this IEndpointRouteBuilder api)
    {
        var sent = api.MapGroup("/patients/{patientId:guid}/invitations").Requires(Permission.Edit);
        sent.MapGet("", ListAsync);
        sent.MapPost("", CreateAsync);
        sent.MapPost("/{id:guid}/resend", ResendAsync);
        sent.MapDelete("/{id:guid}", CancelAsync);

        var received = api.MapGroup("/invitations/{code}");
        received.MapGet("", PreviewAsync).AllowAnonymous();
        received.MapPost("/accept", AcceptAsync);
        received.MapPost("/decline", DeclineAsync);
    }

    /// <summary>
    /// Usa o convite para uma conta que está fora do cuidado. Quem chama abre a transação.
    /// </summary>
    public static async Task<(Patient Patient, Membership Membership)> JoinAsync(
        ZelarDbContext database, Guid userId, string code, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var (patient, invitation) = await LockByCodeAsync(database, code, cancellationToken)
            ?? throw Invalid();
        var membership = await database.Memberships.SingleOrDefaultAsync(
            entity => entity.UserId == userId && entity.PatientId == patient.Id, cancellationToken);
        // Repetir o próprio aceite não muda nada, e não devolve o acesso a quem o perdeu depois.
        if (invitation.AcceptedByUserId == userId && membership is { RemovedAt: null })
        {
            return (patient, membership);
        }

        // Quem já saiu ou foi removido só usa convite enviado depois da última saída, mesmo tendo voltado.
        if (!IsOpen(invitation, now) || invitation.SentAt <= membership?.LastRemovedAt)
        {
            throw Invalid();
        }

        // Os papéis de quem já está no cuidado mudam só pela rota de papéis.
        if (membership is { RemovedAt: null })
        {
            throw AlreadyMember("Você já faz parte do cuidado.");
        }

        membership = Grant(database, membership, invitation, userId, now);
        invitation.AcceptedAt = now;
        invitation.AcceptedByUserId = userId;
        database.AddAudit(
            patient.Id, userId, "accept", nameof(Invitation), invitation.Id, now,
            after: new { membership.Roles });
        await Notifier.InvitationAcceptedAsync(database, invitation, userId, now, cancellationToken);
        await database.SaveChangesAsync(cancellationToken);
        return (patient, membership);
    }

    /// <summary>Cria o vínculo ou reativa o encerrado.</summary>
    private static Membership Grant(
        ZelarDbContext database, Membership? membership, Invitation invitation, Guid userId, DateTimeOffset now)
    {
        if (membership is null)
        {
            membership = new Membership
            {
                UserId = userId,
                PatientId = invitation.PatientId,
                Roles = invitation.Roles,
                Relation = invitation.Relation,
                JoinedAt = now,
            };
            database.Add(membership);
        }
        else
        {
            membership.RemovedAt = null;
            membership.Roles = invitation.Roles;
            membership.Relation = invitation.Relation;
        }

        return membership;
    }

    public static void Cancel(this ZelarDbContext database, Invitation invitation, Guid actorId, DateTimeOffset now)
    {
        invitation.CanceledAt = now;
        database.AddAudit(invitation.PatientId, actorId, "cancel", nameof(Invitation), invitation.Id, now);
    }

    private static async Task<InvitationResponse[]> ListAsync(
        Guid patientId, ZelarDbContext database, TimeProvider clock, CancellationToken cancellationToken)
    {
        var invitations = await database.Invitations.Pending()
            .Where(invitation => invitation.PatientId == patientId)
            .OrderBy(invitation => invitation.Id)
            .ToListAsync(cancellationToken);
        var now = clock.GetUtcNow();
        return [.. invitations.Select(invitation => InvitationResponse.From(invitation, now))];
    }

    private static async Task<IResult> CreateAsync(
        Guid patientId, InvitationRequest request, ClaimsPrincipal principal, ZelarDbContext database,
        TimeProvider clock, CancellationToken cancellationToken)
    {
        var userId = principal.UserId();
        await using var transaction = await database.Database.BeginTransactionAsync(cancellationToken);
        await PatientAccess.LockAsync(database, userId, patientId, Permission.Edit, cancellationToken);
        var contact = request.NormalizedContact;
        var isMember = await (
            from membership in database.Memberships
            where membership.PatientId == patientId && membership.RemovedAt == null
            join user in database.Users on membership.UserId equals user.Id
            where user.Email == contact || user.Phone == contact
            select user).AnyAsync(cancellationToken);
        if (isMember)
        {
            throw AlreadyMember("Essa pessoa já faz parte do cuidado.");
        }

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
        await database.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return Results.Json(
            InvitationResponse.From(invitation, now, code), statusCode: StatusCodes.Status201Created);
    }

    private static async Task<InvitationResponse> ResendAsync(
        Guid patientId, Guid id, ClaimsPrincipal principal, ZelarDbContext database, TimeProvider clock,
        CancellationToken cancellationToken)
    {
        var userId = principal.UserId();
        await using var transaction = await database.Database.BeginTransactionAsync(cancellationToken);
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
        return InvitationResponse.From(invitation, now, code);
    }

    private static async Task<IResult> CancelAsync(
        Guid patientId, Guid id, ClaimsPrincipal principal, ZelarDbContext database, TimeProvider clock,
        CancellationToken cancellationToken)
    {
        var userId = principal.UserId();
        await using var transaction = await database.Database.BeginTransactionAsync(cancellationToken);
        await PatientAccess.LockAsync(database, userId, patientId, Permission.Edit, cancellationToken);
        var invitation = await FindAsync(database, patientId, id, cancellationToken);
        if (invitation.AcceptedAt is not null || invitation.DeclinedAt is not null)
        {
            throw Invalid();
        }

        if (invitation.CanceledAt is null)
        {
            var now = clock.GetUtcNow();
            database.Cancel(invitation, userId, now);
            await database.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        }

        return Results.NoContent();
    }

    private static async Task<InvitationPreview> PreviewAsync(
        string code, ZelarDbContext database, TimeProvider clock, CancellationToken cancellationToken)
    {
        var hash = Sessions.Hash(code);
        var row = await (
            from invitation in database.Invitations
            where invitation.CodeHash == hash
            join patient in database.Patients on invitation.PatientId equals patient.Id
            join user in database.Users on invitation.CreatedByUserId equals user.Id
            select new { invitation, patient.Nickname, user.Name }).SingleOrDefaultAsync(cancellationToken)
            ?? throw ApiError.NotFound();
        var status = row.invitation switch
        {
            { AcceptedAt: not null } => InvitationStatus.Used,
            { CanceledAt: not null } or { DeclinedAt: not null } => InvitationStatus.Canceled,
            var open when open.ExpiresAt <= clock.GetUtcNow() => InvitationStatus.Expired,
            _ => InvitationStatus.Pending,
        };
        return new(row.Nickname, row.Name, row.invitation.Roles, row.invitation.ExpiresAt, status);
    }

    private static async Task<PatientListItem> AcceptAsync(
        string code, ClaimsPrincipal principal, ZelarDbContext database, TimeProvider clock,
        CancellationToken cancellationToken)
    {
        await using var transaction = await database.Database.BeginTransactionAsync(cancellationToken);
        var (patient, membership) = await JoinAsync(
            database, principal.UserId(), code, clock.GetUtcNow(), cancellationToken);
        var consent = await PatientAccess.FindConsentAsync(database, patient.Id, cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return PatientListItem.From(patient, membership, consent);
    }

    private static async Task<IResult> DeclineAsync(
        string code, DeclineRequest? request, ClaimsPrincipal principal, ZelarDbContext database,
        TimeProvider clock, CancellationToken cancellationToken)
    {
        await using var transaction = await database.Database.BeginTransactionAsync(cancellationToken);
        var (patient, invitation) = await LockByCodeAsync(database, code, cancellationToken)
            ?? throw Invalid();
        if (invitation.DeclinedAt is null)
        {
            var now = clock.GetUtcNow();
            if (!IsOpen(invitation, now))
            {
                throw Invalid();
            }

            invitation.DeclinedAt = now;
            invitation.DeclineNote = request?.Note?.Trim();
            database.AddAudit(patient.Id, principal.UserId(), "decline", nameof(Invitation), invitation.Id, now);
            await Notifier.InvitationAnsweredAsync(
                database, invitation, principal.UserId(), "recusou", now, cancellationToken);
            await database.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        }

        return Results.NoContent();
    }

    /// <summary>Lê o convite depois da trava, para ver o que outra requisição acabou de fazer com ele.</summary>
    private static async Task<(Patient Patient, Invitation Invitation)?> LockByCodeAsync(
        ZelarDbContext database, string code, CancellationToken cancellationToken)
    {
        var hash = Sessions.Hash(code);
        var patientId = await database.Invitations
            .Where(invitation => invitation.CodeHash == hash)
            .Select(invitation => (Guid?)invitation.PatientId)
            .SingleOrDefaultAsync(cancellationToken);
        if (patientId is null)
        {
            return null;
        }

        var patient = await PatientEndpoints.LockPatientAsync(database, patientId.Value, cancellationToken);
        // Um reenvio durante a espera troca o código.
        var found = await database.Invitations.SingleOrDefaultAsync(
            invitation => invitation.CodeHash == hash, cancellationToken);
        return found is null ? null : (patient, found);
    }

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

    private static bool IsOpen(Invitation invitation, DateTimeOffset now) =>
        invitation.IsUnanswered && invitation.ExpiresAt > now;

    private static async Task<Invitation> FindAsync(
        ZelarDbContext database, Guid patientId, Guid id, CancellationToken cancellationToken) =>
        await database.Invitations.SingleOrDefaultAsync(
            invitation => invitation.Id == id && invitation.PatientId == patientId, cancellationToken)
        ?? throw ApiError.NotFound();

    private static ApiError AlreadyMember(string message) => new(409, "already_member", message);

    private static ApiError Invalid() => new(409, "invitation_invalid", "Este convite não vale mais.");
}
