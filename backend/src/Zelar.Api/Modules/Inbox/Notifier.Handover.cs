using Microsoft.EntityFrameworkCore;
using Zelar.Api.Data;
using Zelar.Api.Modules.Shifts;
using Zelar.Api.Modules.Team;

namespace Zelar.Api.Modules.Inbox;

public static partial class Notifier
{
    /// <summary>O desfecho do atraso que passou para outra pessoa.</summary>
    private const string HandedOver = "Passou adiante no fim do seu turno";

    /// <summary>
    /// No fim do turno, os atrasos abertos de quem sai vão para quem está em turno; sem ninguém, para os outros
    /// profissionais e, sem eles, para os responsáveis. Se a regra volta a quem sai, ficam com essa pessoa.
    /// </summary>
    public static async Task ShiftLeftAsync(
        ZelarDbContext database, Shift shift, DateTimeOffset now, CancellationToken cancellationToken)
    {
        InboxKind[] late = [InboxKind.LateMedication, InboxKind.LateRoutine, InboxKind.LateVitals];
        var items = await database.InboxItems
            .Where(item => item.PatientId == shift.PatientId && item.RecipientUserId == shift.UserId
                && item.ResolvedAt == null && late.Contains(item.Kind))
            .ToListAsync(cancellationToken);
        // O que a própria passagem resolveu já está marcado aqui, mas ainda não no banco.
        items.RemoveAll(item => item.ResolvedAt is not null);
        if (items.Count == 0)
        {
            return;
        }

        var next = await NextOnDutyAsync(database, shift, cancellationToken);
        if (next.Length == 0 || next.Contains(shift.UserId))
        {
            return;
        }

        foreach (var item in items)
        {
            await PassOnAsync(database, item, next, now, cancellationToken);
        }

        var isResponsible = await database.Memberships.AnyAsync(
            member => member.PatientId == shift.PatientId && member.UserId == shift.UserId && member.RemovedAt == null
                && member.Roles.Contains(Role.Responsible),
            cancellationToken);
        // O atraso que já subiu ao responsável continua com ele, em turno ou não.
        items.RemoveAll(item => isResponsible && now >= item.HappenedAt + DoseNotices.Escalation);
        items.ForEach(item => item.Outcome = HandedOver);
        await CloseAsync(database, items, now, cancellationToken);
    }

    private static async Task<Guid[]> NextOnDutyAsync(
        ZelarDbContext database, Shift shift, CancellationToken cancellationToken)
    {
        var members = await database.Memberships.AsNoTracking()
            .Where(member => member.PatientId == shift.PatientId && member.RemovedAt == null)
            .ToListAsync(cancellationToken);
        var onShift = await database.Shifts.Active()
            .Where(other => other.PatientId == shift.PatientId && other.Id != shift.Id)
            .Select(other => other.UserId)
            .ToListAsync(cancellationToken);
        Guid[] next = [.. members.Select(member => member.UserId).Where(onShift.Contains)];
        if (next.Length > 0)
        {
            return next;
        }

        next =
        [
            .. members.Where(member => member.UserId != shift.UserId && Membership.IsProfessional(member.Roles))
                .Select(member => member.UserId),
        ];
        return next.Length > 0
            ? next
            : [.. members.Where(member => member.Roles.Contains(Role.Responsible)).Select(member => member.UserId)];
    }

    /// <summary>Quem já tem o aviso não recebe outro; quem o tinha passado adiante volta a tê-lo.</summary>
    private static async Task PassOnAsync(
        ZelarDbContext database, InboxItem item, Guid[] recipients, DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        var returned = await database.InboxItems
            .Where(other => other.DedupKey == item.DedupKey && recipients.Contains(other.RecipientUserId)
                && other.Outcome == HandedOver)
            .ToListAsync(cancellationToken);
        returned.ForEach(other => (other.ResolvedAt, other.Outcome) = (null, null));
        await NotifyAsync(
            database,
            new(item.PatientId, item.Kind, item.SubjectType, item.SubjectId, item.DedupKey, item.Title, item.Detail,
                item.HappenedAt),
            recipients, now, cancellationToken);
    }
}
