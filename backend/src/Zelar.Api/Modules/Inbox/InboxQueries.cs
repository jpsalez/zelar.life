using Microsoft.EntityFrameworkCore;
using Zelar.Api.Common;
using Zelar.Api.Data;
using Zelar.Api.Modules.Records;
using Zelar.Api.Modules.Shifts;
using Zelar.Api.Modules.Team;

namespace Zelar.Api.Modules.Inbox;

/// <summary>A caixa de cada um. Item de paciente a que a pessoa perdeu o acesso não aparece (contrato 1.7).</summary>
public static class InboxQueries
{
    private const int GroupSize = 3;
    private static readonly InboxKind[] LateDoseKinds =
        [.. Enum.GetValues<InboxKind>().Where(InboxRules.IsLateDose)];
    private static readonly TimeSpan ReadRetention = TimeSpan.FromDays(30);

    public static async Task<InboxItemResponse[]> ListAsync(
        ZelarDbContext database, Guid userId, string filter, Guid? patientId, DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        var roles = await RolesByPatientAsync(database, userId, patientId, cancellationToken);
        var oldest = now - ReadRetention;
        // Resolvido sai sozinho; o que o dono fez fica à vista.
        var items = Own(database, userId, roles.Keys)
            .Where(item => (item.ResolvedAt == null || item.Outcome != null)
                && (item.ReadAt == null || item.ReadAt > oldest || (item.Pending && item.ResolvedAt == null)));
        items = filter switch
        {
            "pending" => items.Where(item => item.Pending && item.ResolvedAt == null),
            "alerts" => items.Where(item => item.Alert),
            "all" => items,
            _ => throw RecordRules.Invalid(),
        };
        var rows = await items.AsNoTracking()
            .OrderByDescending(item => item.HappenedAt).ThenByDescending(item => item.Id)
            .ToListAsync(cancellationToken);
        var seriesDays = await SeriesDaysAsync(database, rows, cancellationToken);
        return
        [
            .. rows.GroupBy(item => (item.PatientId, Kind: GroupKind(item), Open: item.ResolvedAt == null))
                .SelectMany(group => Collapse(
                    group.Key.Kind, group.Key.Open, [.. group], roles[group.Key.PatientId], now, seriesDays))
                // A emergência aberta vem antes de tudo.
                .OrderByDescending(item => item.Pending && item.Kind == InboxKind.Emergency)
                .ThenByDescending(item => item.Pending).ThenByDescending(item => item.HappenedAt),
        ];
    }

    public static async Task<int> CountPendingAsync(
        ZelarDbContext database, Guid userId, CancellationToken cancellationToken)
    {
        var roles = await RolesByPatientAsync(database, userId, null, cancellationToken);
        return await Own(database, userId, roles.Keys)
            .CountAsync(item => item.Pending && item.ResolvedAt == null, cancellationToken);
    }

    /// <summary>O id de um grupo é o do item mais novo: ler o grupo marca todos os que ele representa.</summary>
    public static async Task ReadAsync(
        ZelarDbContext database, InboxItem item, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var kinds = GroupKind(item) == InboxKind.LateGroup ? LateDoseKinds : [item.Kind];
        var alike = await database.InboxItems
            .Where(other => other.RecipientUserId == item.RecipientUserId && other.PatientId == item.PatientId
                && kinds.Contains(other.Kind) && other.ResolvedAt == null)
            .OrderByDescending(other => other.HappenedAt).ThenByDescending(other => other.Id)
            .ToListAsync(cancellationToken);
        var isGroup = InboxRules.Groups(item.Kind) && alike.Count >= GroupSize && alike[0].Id == item.Id;
        foreach (var read in isGroup ? alike : [item])
        {
            read.ReadAt ??= now;
        }

        await database.SaveChangesAsync(cancellationToken);
    }

    /// <summary>Os que ainda pedem ação ficam como não lidos.</summary>
    public static async Task ReadAllAsync(
        ZelarDbContext database, Guid userId, Guid? patientId, DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        var roles = await RolesByPatientAsync(database, userId, patientId, cancellationToken);
        await Own(database, userId, roles.Keys)
            .Where(item => item.ReadAt == null && !(item.Pending && item.ResolvedAt == null))
            .ExecuteUpdateAsync(update => update.SetProperty(item => item.ReadAt, now), cancellationToken);
    }

    /// <summary>O item de outra pessoa, ou de paciente sem acesso, não existe.</summary>
    public static async Task<(InboxItem Item, Role[] Roles)> FindAsync(
        ZelarDbContext database, Guid userId, Guid itemId, CancellationToken cancellationToken)
    {
        var item = await database.InboxItems.SingleOrDefaultAsync(
            entity => entity.Id == itemId && entity.RecipientUserId == userId, cancellationToken)
            ?? throw ApiError.NotFound();
        return (item, await PatientAccess.RolesAsync(database, userId, item.PatientId, cancellationToken));
    }

    /// <param name="seriesDays">Os turnos de série entre os assuntos; só a lista os lê, para oferecer a ação.</param>
    public static InboxItemResponse Response(
        InboxItem item, Role[] roles, DateTimeOffset now, IReadOnlySet<string>? seriesDays = null)
    {
        var open = item.ResolvedAt is null;
        return new(
            item.Id, item.PatientId, item.Kind, item.Title, item.Detail, item.HappenedAt, item.CreatedAt,
            item.ReadAt is not null, item.Pending && open, item.Alert,
            open ? OfferedActions(item, roles, now, seriesDays) : [], item.SubjectId, item.Link,
            item.SubjectType == SubjectTypes.ShiftRequest ? item.SubjectId : null, item.Outcome);
    }

    /// <summary>
    /// "Me prontifico" some quando já é tarde para um pedido (contrato 5.8); "este e os seguintes" só existe no dia
    /// de uma série.
    /// </summary>
    private static InboxAction[] OfferedActions(
        InboxItem item, Role[] roles, DateTimeOffset now, IReadOnlySet<string>? seriesDays)
    {
        var tooLate = item.Kind == InboxKind.ShiftVacant
            && ScheduleRules.RequestExpiry(now, ShiftNotices.VacancyStart(item.SubjectId)) <= now;
        var inSeries = seriesDays?.Contains(item.SubjectId) == true;
        return
        [
            .. InboxRules.ActionsOf(item.Kind, item.Pending, roles).Where(action => action switch
            {
                InboxAction.Volunteer => !tooLate,
                InboxAction.ConfirmFollowing => inSeries,
                _ => true,
            }),
        ];
    }

    private static async Task<HashSet<string>> SeriesDaysAsync(
        ZelarDbContext database, List<InboxItem> items, CancellationToken cancellationToken)
    {
        var shiftIds = items
            .Where(item => item.Kind == InboxKind.ShiftUnconfirmed && item.ResolvedAt is null)
            .Select(item => Guid.Parse(item.SubjectId))
            .ToList();
        if (shiftIds.Count == 0)
        {
            return [];
        }

        var inSeries = await database.Shifts
            .Where(shift => shiftIds.Contains(shift.Id) && shift.SeriesId != null)
            .Select(shift => shift.Id)
            .ToListAsync(cancellationToken);
        return [.. inSeries.Select(id => id.ToString())];
    }

    public static Task<ExportedInboxItem[]> ExportAsync(
        ZelarDbContext database, Guid patientId, CancellationToken cancellationToken) =>
        (from item in database.InboxItems
         where item.PatientId == patientId
         join user in database.Users on item.RecipientUserId equals user.Id
         orderby item.CreatedAt, item.Id
         select new ExportedInboxItem(
             user.Name, item.Kind, item.Title, item.Detail, item.CreatedAt, item.ReadAt, item.ResolvedAt,
             item.Outcome))
        .ToArrayAsync(cancellationToken);

    /// <summary>Os atrasos de dose contam juntos.</summary>
    private static InboxKind GroupKind(InboxItem item) =>
        InboxRules.IsLateDose(item.Kind) ? InboxKind.LateGroup : item.Kind;

    /// <summary>"3 ou mais iguais viram um" (contrato 6): calculado na leitura, representado pelo mais novo.</summary>
    private static IEnumerable<InboxItemResponse> Collapse(
        InboxKind groupKind, bool open, InboxItem[] items, Role[] roles, DateTimeOffset now,
        IReadOnlySet<string> seriesDays)
    {
        var responses = items.Select(item => Response(item, roles, now, seriesDays)).ToArray();
        if (!open || responses.Length < GroupSize || !InboxRules.Groups(groupKind))
        {
            return responses;
        }

        var isLate = groupKind == InboxKind.LateGroup;
        return
        [
            responses[0] with
            {
                Kind = groupKind,
                Title = isLate
                    ? $"{responses.Length} itens atrasados"
                    : $"{responses[0].Title} ({responses.Length})",
                Read = responses.All(item => item.Read),
                Count = responses.Length,
                Children = responses,
            },
        ];
    }

    private static IQueryable<InboxItem> Own(
        ZelarDbContext database, Guid userId, IEnumerable<Guid> patientIds)
    {
        var ids = patientIds.ToList();
        return database.InboxItems.Where(item => item.RecipientUserId == userId && ids.Contains(item.PatientId));
    }

    private static async Task<Dictionary<Guid, Role[]>> RolesByPatientAsync(
        ZelarDbContext database, Guid userId, Guid? patientId, CancellationToken cancellationToken)
    {
        if (patientId is { } id)
        {
            return new() { [id] = await PatientAccess.RolesAsync(database, userId, id, cancellationToken) };
        }

        return await database.Memberships.AsNoTracking()
            .Where(member => member.UserId == userId && member.RemovedAt == null)
            .ToDictionaryAsync(member => member.PatientId, member => member.Roles, cancellationToken);
    }
}
