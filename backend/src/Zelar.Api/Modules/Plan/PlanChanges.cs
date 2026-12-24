using Microsoft.EntityFrameworkCore;
using Zelar.Api.Common;
using Zelar.Api.Data;
using Zelar.Api.Modules.Inbox;
using Zelar.Api.Modules.Records;
using Zelar.Api.Modules.Team;

namespace Zelar.Api.Modules.Plan;

/// <summary>A confirmação "Vi a mudança": uma por pessoa e versão (contrato 2.6).</summary>
public class PlanChangeSeen
{
    public required Guid PlanItemVersionId { get; init; }
    public required Guid UserId { get; init; }

    /// <summary>Hora do aparelho.</summary>
    public required DateTimeOffset SeenAt { get; init; }
}

public record ExportedPlanChangeSeen(Guid VersionId, string By, DateTimeOffset SeenAt);

/// <summary>Uma mudança como aparece para quem lê a passagem.</summary>
public record PlanChange(
    Guid Id, string Description, bool Medication, DateTimeOffset EffectiveFrom, DateTimeOffset? SeenAt);

public record PlanChangeSeenRequest(DateTimeOffset SeenAt);

/// <summary>O "Vi a mudança" pela fila do aparelho.</summary>
public record QueuedPlanChangeSeen(Guid VersionId, DateTimeOffset SeenAt);

/// <summary>O que o leitor precisa para saber o que mudou e o que já confirmou.</summary>
public record ReaderPlanChanges(
    IReadOnlyList<PlanItem> Items, DateTimeOffset? LastShiftEnd, IReadOnlyDictionary<Guid, DateTimeOffset> Seen,
    DateTimeOffset AsOf)
{
    /// <summary>Desde o fim do último turno da pessoa; sem nenhum, desde <paramref name="fallback"/>.</summary>
    public PlanChange[] Since(DateTimeOffset fallback, DateTimeOffset? until = null) =>
        ToChanges(PlanChanges.Standing(Items, LastShiftEnd ?? fallback, AsOf)
            .Where(change => until is null || change.Version.CreatedAt <= until));

    /// <summary>As feitas num período, mesmo que depois substituídas: o que uma passagem antiga mostrava.</summary>
    public PlanChange[] Between(DateTimeOffset start, DateTimeOffset end) =>
        ToChanges(
            from item in Items
            from version in item.Versions
            where version.CreatedAt > start && version.CreatedAt <= end
            select (item, version));

    /// <summary>Medicação primeiro.</summary>
    private PlanChange[] ToChanges(IEnumerable<(PlanItem Item, PlanItemVersion Version)> changes) =>
    [
        .. changes
            .OrderBy(change => change.Item.Kind).ThenBy(change => change.Version.PlanVersion)
            .Select(change => new PlanChange(
                change.Version.Id, PlanText.Change(change.Item.Kind, change.Version),
                change.Item.Kind == PlanItemKind.Medication, change.Version.EffectiveFrom,
                Seen.TryGetValue(change.Version.Id, out var seenAt) ? seenAt : null)),
    ];
}

public static class PlanChanges
{
    /// <summary>As criadas depois de <paramref name="after"/> que nenhuma outra substituiu.</summary>
    public static IEnumerable<(PlanItem Item, PlanItemVersion Version)> Standing(
        IEnumerable<PlanItem> items, DateTimeOffset after, DateTimeOffset now) =>
        from item in items
        from version in item.Versions
        where version.CreatedAt > after && version.SupersededAt is null
            && !item.Versions.Any(newer => newer.SupersededAt is null && newer.PlanVersion > version.PlanVersion
                && newer.EffectiveFrom <= now)
        select (item, version);

    /// <param name="asOf">Só contam como anteriores os turnos já encerrados neste instante.</param>
    public static async Task<ReaderPlanChanges> ForReaderAsync(
        ZelarDbContext database, Guid userId, Guid patientId, DateTimeOffset asOf,
        CancellationToken cancellationToken)
    {
        var items = await PlanQueries.ItemsAsync(database, patientId, cancellationToken);
        var lastShiftEnd = await database.Shifts
            .Where(shift => shift.PatientId == patientId && shift.UserId == userId && shift.EndedAt < asOf)
            .MaxAsync(shift => shift.EndedAt, cancellationToken);
        return new(items, lastShiftEnd, await SeenByAsync(database, userId, patientId, cancellationToken), asOf);
    }

    /// <summary>
    /// Por remédio, a mudança que o cuidador ainda não confirmou, desde que entrou no cuidado.
    /// </summary>
    public static async Task<Dictionary<Guid, Guid>> UnseenAsync(
        ZelarDbContext database, Guid userId, Guid patientId, IEnumerable<PlanItem> items, DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        var member = await database.Memberships.AsNoTracking().SingleAsync(
            entity => entity.UserId == userId && entity.PatientId == patientId, cancellationToken);
        if (!member.Roles.Contains(Role.Caregiver))
        {
            return [];
        }

        var seen = await SeenByAsync(database, userId, patientId, cancellationToken);
        var medications = items.Where(item => item.Kind == PlanItemKind.Medication);
        return Standing(medications, member.JoinedAt, now)
            .Where(change => change.Version.AuthorUserId != userId && !seen.ContainsKey(change.Version.Id))
            .GroupBy(change => change.Item.Id, change => change.Version)
            .ToDictionary(group => group.Key, group => group.MaxBy(version => version.PlanVersion)!.Id);
    }

    /// <summary>Repetir não muda nada.</summary>
    /// <returns>Falso se já estava confirmada.</returns>
    public static async Task<bool> ConfirmAsync(
        ZelarDbContext database, Guid userId, Guid patientId, Guid versionId, DateTimeOffset seenAt,
        bool fromOutbox, CancellationToken cancellationToken)
    {
        seenAt = seenAt.ToUniversalTime();
        if (!RecordRules.IsSupported(seenAt.Year))
        {
            throw RecordRules.Invalid();
        }

        await using var transaction = await database.Database.BeginTransactionAsync(cancellationToken);
        var (_, roles, _) = await PatientAccess.LockToRecordAsync(
            database, userId, patientId, fromOutbox ? seenAt : null, cancellationToken);
        if (!roles.Contains(Role.Responsible) && !roles.Contains(Role.Caregiver))
        {
            throw new ApiError(403, "forbidden", "Você não tem permissão para isso.");
        }

        var isMedicationChange = await database.PlanItemVersions.AnyAsync(
            version => version.Id == versionId && database.PlanItems.Any(item => item.Id == version.PlanItemId
                && item.PatientId == patientId && item.Kind == PlanItemKind.Medication),
            cancellationToken);
        if (!isMedicationChange)
        {
            throw ApiError.NotFound();
        }

        if (await database.PlanChangesSeen.AnyAsync(
            entity => entity.PlanItemVersionId == versionId && entity.UserId == userId, cancellationToken))
        {
            return false;
        }

        database.Add(new PlanChangeSeen { PlanItemVersionId = versionId, UserId = userId, SeenAt = seenAt });
        await Notifier.ChangesSeenAsync(database, userId, [versionId], seenAt, cancellationToken);
        await database.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return true;
    }

    public static Task<ExportedPlanChangeSeen[]> ExportSeenAsync(
        ZelarDbContext database, Guid patientId, CancellationToken cancellationToken) =>
        (from seen in database.PlanChangesSeen
         join version in database.PlanItemVersions on seen.PlanItemVersionId equals version.Id
         join item in database.PlanItems on version.PlanItemId equals item.Id
         where item.PatientId == patientId
         join user in database.Users on seen.UserId equals user.Id
         orderby seen.SeenAt, seen.PlanItemVersionId
         select new ExportedPlanChangeSeen(seen.PlanItemVersionId, user.Name, seen.SeenAt))
        .ToArrayAsync(cancellationToken);

    private static Task<Dictionary<Guid, DateTimeOffset>> SeenByAsync(
        ZelarDbContext database, Guid userId, Guid patientId, CancellationToken cancellationToken) =>
        (from seen in database.PlanChangesSeen
         where seen.UserId == userId
         join version in database.PlanItemVersions on seen.PlanItemVersionId equals version.Id
         join item in database.PlanItems on version.PlanItemId equals item.Id
         where item.PatientId == patientId
         select seen)
        .ToDictionaryAsync(seen => seen.PlanItemVersionId, seen => seen.SeenAt, cancellationToken);
}
