using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Zelar.Api.Common;
using Zelar.Api.Data;
using Zelar.Api.Modules.Plan;
using Zelar.Api.Modules.Records;
using Zelar.Api.Modules.Shifts;
using Zelar.Api.Modules.Team;

namespace Zelar.Api.Modules.Assistant.Tools;

public enum AccessOperation
{
    Invite,
    Resend,
    Cancel,
    Roles,
    Remove,
}

/// <param name="TargetId">O membro ou o convite; vazio em um convite novo.</param>
public record AccessCommand(AccessOperation Operation, Guid TargetId, InvitationRequest? Invitation, Role[] Roles);

public class ProposeAccessChangeTool(ZelarDbContext database, Proposer proposer, TimeProvider clock)
    : ProposalTool<AccessCommand>(proposer)
{
    public override string Name => "propose_access_change";

    public override string Description =>
        "Propõe mudar quem tem acesso: convidar (invite), reenviar ou cancelar um convite (resend, cancel), mudar "
        + "papéis (roles) e remover alguém (remove).";

    public override IReadOnlyDictionary<string, JsonElement> Parameters { get; } = new Dictionary<string, JsonElement>
    {
        ["operation"] = ToolInput.Schema(ToolInput.OneOf<AccessOperation>()),
        ["memberOrInviteId"] = ToolInput.Described("De get_schedule; vazio em invite."),
        ["name"] = ToolInput.Described("Só em invite: o nome."),
        ["relation"] = ToolInput.Described("Só em invite: a relação que a pessoa disse, como neto ou primo da Carla."),
        ["contact"] = ToolInput.Described("Só em invite: o celular ou o e-mail que a pessoa disse."),
        ["roles"] = ToolInput.Schema(new
        {
            type = "array",
            description = "Em invite e roles: os papéis que a pessoa terá. Quem é da família: family; profissional: "
                + "caregiver; quem organiza o cuidado: também responsible. Todo familiar também é cuidador: "
                + "não ofereça deixar só familiar.",
            items = ToolInput.OneOf<Role>(),
        }),
    };

    public override Permission PermissionFor(ToolCall call) => Permission.Edit;

    protected override Task<AccessCommand> ReadAsync(
        ToolCall call, ProposalContext context, CancellationToken cancellationToken)
    {
        var operation = RecordCareData.Choice<AccessOperation>(call.Optional("operation"))
            ?? throw RecordRules.Invalid();
        var roles = Membership.Complete(call.Texts("roles")
            .Select(role => RecordCareData.Choice<Role>(role) ?? throw RecordRules.Invalid()));
        if (operation == AccessOperation.Invite)
        {
            var invitation = new InvitationRequest(
                call.Text("name").Trim(), call.Text("relation").Trim(), call.Text("contact").Trim(), roles);
            Validate(invitation);
            return Task.FromResult(new AccessCommand(operation, Guid.Empty, invitation, roles));
        }

        if (operation == AccessOperation.Roles && roles.Length == 0)
        {
            throw RecordRules.Invalid("Pergunte à pessoa os papéis.");
        }

        return Task.FromResult(new AccessCommand(operation, call.Id("memberOrInviteId"), null, roles));
    }

    protected override Task<ReplyBody> PreviewAsync(
        AccessCommand command, ProposalContext context, CancellationToken cancellationToken) =>
        command.Operation switch
        {
            AccessOperation.Invite => PreviewInviteAsync(command.Invitation!, context.Patient.Id, cancellationToken),
            AccessOperation.Resend or AccessOperation.Cancel =>
                PreviewInvitationAsync(command, context, cancellationToken),
            _ => PreviewMemberAsync(command, context.Patient.Id, cancellationToken),
        };

    protected override async Task<Applied> ApplyAsync(
        AccessCommand command, ProposalContext context, CancellationToken cancellationToken)
    {
        var (userId, patientId, id) = (context.UserId, context.Patient.Id, command.TargetId);
        switch (command.Operation)
        {
            case AccessOperation.Invite:
                var (sent, code) = await InvitationWriter.CreateAsync(
                    database, userId, patientId, command.Invitation!, clock, cancellationToken);
                return new(nameof(Invitation), sent.Id, code, $"Convidar {command.Invitation!.Name}");
            case AccessOperation.Resend:
                var (_, newCode) = await InvitationWriter.ResendAsync(
                    database, userId, patientId, id, clock, cancellationToken);
                return new(nameof(Invitation), id, newCode);
            case AccessOperation.Cancel:
                await InvitationWriter.CancelAsync(database, userId, patientId, id, clock, cancellationToken);
                return new(nameof(Invitation), id);
            case AccessOperation.Roles:
                await MemberWriter.ChangeRolesAsync(
                    database, userId, patientId, id, command.Roles, clock, cancellationToken);
                break;
            default:
                await MemberWriter.RemoveAsync(database, userId, patientId, id, clock, cancellationToken);
                break;
        }

        var membershipId = await database.Memberships
            .Where(membership => membership.PatientId == patientId && membership.UserId == id)
            .Select(membership => membership.Id)
            .SingleAsync(cancellationToken);
        return new(nameof(Membership), membershipId);
    }

    private async Task<ReplyBody> PreviewInviteAsync(
        InvitationRequest invitation, Guid patientId, CancellationToken cancellationToken)
    {
        var contact = invitation.NormalizedContact;
        // Havendo um pendente, só passa adiante se estiver vencido: é cancelado.
        var replaces = await database.Invitations.Pending().AnyAsync(
            previous => previous.PatientId == patientId && previous.Contact == contact, cancellationToken);
        return Confirmation(
            $"Convidar {invitation.Name} ({contact})", "Fora do cuidado",
            $"Convite como {Names(invitation.Roles)} ({invitation.Relation}), válido por 7 dias"
            + (replaces ? "; o convite vencido para este contato é cancelado" : ""));
    }

    private async Task<ReplyBody> PreviewInvitationAsync(
        AccessCommand command, ProposalContext context, CancellationToken cancellationToken)
    {
        var invitation = await database.Invitations.Pending().AsNoTracking().SingleOrDefaultAsync(
            entity => entity.Id == command.TargetId && entity.PatientId == context.Patient.Id, cancellationToken)
            ?? throw InvitationWriter.Invalid();
        var sentAt = PatientTime.DayAndTime(invitation.SentAt, context.Patient.TimeZone);
        var before = $"Convite como {Names(invitation.Roles)}, enviado em {sentAt}";
        return command.Operation == AccessOperation.Resend
            ? Confirmation(
                $"Reenviar o convite de {invitation.Name}", before,
                "Link novo, válido por 7 dias; o anterior deixa de valer e o convite passa a ser seu")
            : Confirmation($"Cancelar o convite de {invitation.Name}", before, "Convite cancelado");
    }

    private async Task<ReplyBody> PreviewMemberAsync(
        AccessCommand command, Guid patientId, CancellationToken cancellationToken)
    {
        var member = await (
            from membership in database.Memberships.AsNoTracking()
            where membership.PatientId == patientId && membership.UserId == command.TargetId
                && membership.RemovedAt == null
            join user in database.Users on membership.UserId equals user.Id
            select new { user.Name, membership.Roles }).SingleOrDefaultAsync(cancellationToken)
            ?? throw ApiError.NotFound();
        var removes = command.Operation == AccessOperation.Remove;
        if (!removes && member.Roles.Order().SequenceEqual(command.Roles))
        {
            throw RecordRules.Invalid("Essa pessoa já tem esses papéis.");
        }

        Role[] roles = removes ? [] : command.Roles;
        var effects = await SideEffectsAsync(patientId, command.TargetId, member.Roles, roles, cancellationToken);
        var before = $"Papéis: {Names(member.Roles)}";
        return removes
            ? Confirmation($"Remover {member.Name}", before, $"Fora do cuidado{effects}")
            : Confirmation($"Mudar os papéis de {member.Name}", before, $"Papéis: {Names(roles)}{effects}");
    }

    /// <summary>O que perder um papel, ou sair, desfaz junto.</summary>
    private async Task<string> SideEffectsAsync(
        Guid patientId, Guid userId, Role[] had, Role[] keeps, CancellationToken cancellationToken)
    {
        var effects = "";
        if (keeps.Length == 0)
        {
            effects += "; os turnos futuros ficam sem ninguém e os pedidos de horário são cancelados";
            if (await database.Shifts.Active().AnyAsync(
                shift => shift.PatientId == patientId && shift.UserId == userId, cancellationToken))
            {
                effects += "; o turno em andamento é encerrado";
            }
        }

        if (!had.Contains(Role.Responsible) || keeps.Contains(Role.Responsible))
        {
            return effects;
        }

        var invited = await database.Invitations.Pending()
            .Where(invitation => invitation.PatientId == patientId && invitation.CreatedByUserId == userId)
            .OrderBy(invitation => invitation.Id)
            .Select(invitation => invitation.Name)
            .ToListAsync(cancellationToken);
        return invited.Count == 0
            ? effects
            : $"{effects}; os convites que enviou são cancelados ({PlanText.JoinList(invited)})";
    }

    private static string Names(Role[] roles) =>
        string.Join(", ", roles.Order().Select(role => role switch
        {
            Role.Responsible => "responsável",
            Role.Caregiver => "cuidador",
            _ => "familiar",
        }));
}
