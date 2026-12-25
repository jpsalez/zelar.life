using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using Zelar.Api.Common;
using Zelar.Api.Data;
using Zelar.Api.Modules.Auth;
using Zelar.Api.Modules.Inbox;
using Zelar.Api.Modules.Patients;
using Zelar.Api.Modules.Shifts;

namespace Zelar.Api.Modules.Team;

/// <summary>O convite vale só pelo código do link. Toda mudança nele trava antes o paciente.</summary>
public static class InvitationEndpoints
{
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
            ?? throw InvitationWriter.Invalid();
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
            throw InvitationWriter.Invalid();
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
        var (invitation, code) = await InvitationWriter.CreateAsync(
            database, principal.UserId(), patientId, request, clock, cancellationToken);
        return Results.Json(
            InvitationResponse.From(invitation, clock.GetUtcNow(), code), statusCode: StatusCodes.Status201Created);
    }

    private static async Task<InvitationResponse> ResendAsync(
        Guid patientId, Guid id, ClaimsPrincipal principal, ZelarDbContext database, TimeProvider clock,
        CancellationToken cancellationToken)
    {
        var (invitation, code) = await InvitationWriter.ResendAsync(
            database, principal.UserId(), patientId, id, clock, cancellationToken);
        return InvitationResponse.From(invitation, clock.GetUtcNow(), code);
    }

    private static async Task<IResult> CancelAsync(
        Guid patientId, Guid id, ClaimsPrincipal principal, ZelarDbContext database, TimeProvider clock,
        CancellationToken cancellationToken)
    {
        await InvitationWriter.CancelAsync(database, principal.UserId(), patientId, id, clock, cancellationToken);
        return Results.NoContent();
    }

    private static async Task<InvitationPreview> PreviewAsync(
        string code, ClaimsPrincipal principal, ZelarDbContext database, TimeProvider clock,
        CancellationToken cancellationToken)
    {
        var hash = Sessions.Hash(code);
        var row = await (
            from invitation in database.Invitations
            where invitation.CodeHash == hash
            join patient in database.Patients on invitation.PatientId equals patient.Id
            join user in database.Users on invitation.CreatedByUserId equals user.Id
            select new { invitation, patient.Nickname, user.Name }).SingleOrDefaultAsync(cancellationToken)
            ?? throw ApiError.NotFound();
        bool? alreadyMember = principal.Identity?.IsAuthenticated == true
            ? await database.Memberships.AnyAsync(
                membership => membership.PatientId == row.invitation.PatientId
                    && membership.UserId == principal.UserId() && membership.RemovedAt == null,
                cancellationToken)
            : null;
        return new(row.Nickname, row.Name, row.invitation.Roles, row.invitation.ExpiresAt,
            row.invitation.StatusAt(clock.GetUtcNow()), alreadyMember);
    }

    private static async Task<PatientListItem> AcceptAsync(
        string code, ClaimsPrincipal principal, ZelarDbContext database, TimeProvider clock,
        CancellationToken cancellationToken)
    {
        var userId = principal.UserId();
        await using var transaction = await database.Database.BeginTransactionAsync(cancellationToken);
        var (patient, membership) = await JoinAsync(database, userId, code, clock.GetUtcNow(), cancellationToken);
        var consent = await PatientAccess.FindConsentAsync(database, patient.Id, cancellationToken);
        // Quem volta ao cuidado pode ter feito turnos antes de sair.
        var hadShift = await ShiftRules.HadShiftAsync(database, userId, patient.Id, cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return PatientListItem.From(patient, membership, consent, hadShift);
    }

    private static async Task<IResult> DeclineAsync(
        string code, DeclineRequest? request, ClaimsPrincipal principal, ZelarDbContext database,
        TimeProvider clock, CancellationToken cancellationToken)
    {
        await using var transaction = await database.Database.BeginTransactionAsync(cancellationToken);
        var (patient, invitation) = await LockByCodeAsync(database, code, cancellationToken)
            ?? throw InvitationWriter.Invalid();
        if (invitation.DeclinedAt is null)
        {
            var now = clock.GetUtcNow();
            if (!IsOpen(invitation, now))
            {
                throw InvitationWriter.Invalid();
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

    private static bool IsOpen(Invitation invitation, DateTimeOffset now) =>
        invitation.IsUnanswered && invitation.ExpiresAt > now;

    private static ApiError AlreadyMember(string message) => new(409, "already_member", message);
}
