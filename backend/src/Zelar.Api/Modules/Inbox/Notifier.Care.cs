using Microsoft.EntityFrameworkCore;
using Zelar.Api.Data;
using Zelar.Api.Modules.Plan;
using Zelar.Api.Modules.Team;

namespace Zelar.Api.Modules.Inbox;

/// <summary>Plano de cuidados e equipe.</summary>
public static partial class Notifier
{
    /// <summary>A mudança de um remédio pede "Vi a mudança" a quem cuida; a de rotina só informa.</summary>
    public static async Task PlanChangedAsync(
        ZelarDbContext database, PlanItem item, PlanItemVersion version, DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        var isMedication = item.Kind == PlanItemKind.Medication;
        // Uma mudança agendada não tira o aviso da versão que continua valendo até lá.
        var replaced = item.Versions.Where(other => other.Id != version.Id
            && (other.SupersededAt is not null || version.EffectiveFrom <= now));
        await ResolveAsync(
            database, SubjectTypes.PlanVersion, [.. replaced.Select(other => other.Id.ToString())], now,
            cancellationToken);
        var (kind, key, title) = isMedication
            ? (InboxKind.MedicationChanged, "medication_changed", "Mudança de medicação")
            : (InboxKind.PlanChanged, "plan_changed", "Plano alterado");
        IEnumerable<Guid> recipients = await CaringAsync(
            database, item.PatientId, version.AuthorUserId, now, cancellationToken);
        if (!isMedication)
        {
            recipients = recipients.Union(await MembersAsync(
                database, item.PatientId, version.AuthorUserId, cancellationToken, Role.Responsible));
        }

        await NotifyAsync(
            database,
            new(item.PatientId, kind, SubjectTypes.PlanVersion, version.Id.ToString(), $"{key}:{version.Id}", title,
                PlanText.Heading(item.Kind, version), now),
            recipients, now, cancellationToken);
    }

    /// <summary>
    /// Quem lida com o dia a dia, menos o autor: os profissionais e quem está na escala; sem ninguém, os
    /// responsáveis; sem outro responsável, todos.
    /// </summary>
    private static async Task<Guid[]> CaringAsync(
        ZelarDbContext database, Guid patientId, Guid authorId, DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        var members = await database.Memberships.AsNoTracking()
            .Where(member => member.PatientId == patientId && member.RemovedAt == null && member.UserId != authorId)
            .ToListAsync(cancellationToken);
        var scheduled = await database.Shifts
            .Where(shift => shift.PatientId == patientId && shift.CanceledAt == null && shift.EndedAt == null
                && (shift.StartedAt != null || shift.PlannedEnd > now))
            .Select(shift => shift.UserId)
            .ToListAsync(cancellationToken);
        var caring = members
            .Where(member => Membership.IsProfessional(member.Roles) || scheduled.Contains(member.UserId))
            .ToList();
        if (caring.Count == 0)
        {
            caring = [.. members.Where(member => member.Roles.Contains(Role.Responsible))];
        }

        return [.. (caring.Count > 0 ? caring : members).Select(member => member.UserId)];
    }

    /// <summary>
    /// "Vi a mudança" vale só para quem confirmou. Uma versão já em vigor leva junto as anteriores do item, que
    /// ficam na Caixa quando ela nasceu agendada.
    /// </summary>
    public static async Task ChangesSeenAsync(
        ZelarDbContext database, Guid userId, IReadOnlyCollection<Guid> versionIds, DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        var seen = await (
            from version in database.PlanItemVersions
            where versionIds.Contains(version.Id)
            from covered in database.PlanItemVersions
            where covered.PlanItemId == version.PlanItemId && (covered.Id == version.Id
                || (version.EffectiveFrom <= now && covered.PlanVersion < version.PlanVersion))
            select covered.Id).ToListAsync(cancellationToken);
        await ResolveAsync(
            database, SubjectTypes.PlanVersion, [.. seen.Select(id => id.ToString())], now, cancellationToken,
            InboxKind.MedicationChanged, userId);
    }

    /// <summary>Ao responsável vai a resposta do convite; à família, que alguém entrou.</summary>
    public static async Task InvitationAcceptedAsync(
        ZelarDbContext database, Invitation invitation, Guid userId, DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        await InvitationAnsweredAsync(database, invitation, userId, "aceitou", now, cancellationToken);
        var responsibles = await MembersAsync(
            database, invitation.PatientId, userId, cancellationToken, Role.Responsible);
        var family = await MembersAsync(database, invitation.PatientId, userId, cancellationToken, Role.Family);
        await NotifyAsync(
            database,
            new(invitation.PatientId, InboxKind.FamilyJoined, SubjectTypes.Invitation, invitation.Id.ToString(),
                $"family_joined:{invitation.Id}", "Novo na equipe", $"{invitation.Name} entrou no cuidado.", now),
            family.Except(responsibles), now, cancellationToken);
    }

    public static async Task InvitationAnsweredAsync(
        ZelarDbContext database, Invitation invitation, Guid userId, string answer, DateTimeOffset now,
        CancellationToken cancellationToken) =>
        await NotifyAsync(
            database,
            new(invitation.PatientId, InboxKind.RequestAnswered, SubjectTypes.Invitation, invitation.Id.ToString(),
                $"request_answered:{invitation.Id}", "Resposta ao convite",
                $"{invitation.Name} {answer} o convite.", now),
            await MembersAsync(database, invitation.PatientId, userId, cancellationToken, Role.Responsible), now,
            cancellationToken);

    /// <summary>Saída ou troca de papel.</summary>
    public static async Task FamilyChangedAsync(
        ZelarDbContext database, Membership membership, Guid actorId, string what, DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        var name = await NameAsync(database, membership.UserId, cancellationToken);
        await NotifyAsync(
            database,
            new(membership.PatientId, InboxKind.FamilyChanged, SubjectTypes.Membership, membership.Id.ToString(),
                $"family_changed:{membership.Id}:{now.ToUnixTimeMilliseconds()}", "Mudança na equipe",
                $"{name} {what}.", now),
            await MembersAsync(
                database, membership.PatientId, actorId, cancellationToken, Role.Responsible, Role.Family),
            now, cancellationToken);
    }

    public static async Task QuestionAskedAsync(
        ZelarDbContext database, Question question, CancellationToken cancellationToken)
    {
        var name = await NameAsync(database, question.AuthorUserId, cancellationToken);
        await NotifyAsync(
            database,
            new(question.PatientId, InboxKind.Question, SubjectTypes.Question, question.Id.ToString(),
                $"question:{question.Id}", $"Dúvida de {name}", "Abra para ler e responder.", question.CreatedAt),
            await MembersAsync(
                database, question.PatientId, question.AuthorUserId, cancellationToken, Role.Responsible),
            question.CreatedAt, cancellationToken);
    }

    /// <summary>A primeira resposta resolve a dúvida para todos os responsáveis.</summary>
    public static async Task QuestionAnsweredAsync(
        ZelarDbContext database, Question question, CancellationToken cancellationToken)
    {
        var (id, at) = (question.Id.ToString(), question.AnsweredAt!.Value);
        await ResolveAsync(database, SubjectTypes.Question, [id], at, cancellationToken, InboxKind.Question);
        // Quem saiu do cuidado não recebe, nem quem respondeu à própria dúvida.
        var others = await MembersAsync(
            database, question.PatientId, question.AnsweredByUserId!.Value, cancellationToken,
            Enum.GetValues<Role>());
        await NotifyAsync(
            database,
            new(question.PatientId, InboxKind.QuestionAnswered, SubjectTypes.Question, id,
                $"question_answered:{id}", "Sua dúvida foi respondida", "Abra para ler a resposta.", at),
            others.Where(userId => userId == question.AuthorUserId), at, cancellationToken);
    }
}
