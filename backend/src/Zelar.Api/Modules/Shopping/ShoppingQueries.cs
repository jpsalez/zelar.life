using Microsoft.EntityFrameworkCore;
using Zelar.Api.Data;

namespace Zelar.Api.Modules.Shopping;

public static class ShoppingQueries
{
    private static readonly TimeSpan DoneRetention = TimeSpan.FromDays(7);

    /// <summary>Os abertos, os assumidos e os concluídos dos últimos 7 dias.</summary>
    public static Task<SupplyResponse[]> ListAsync(
        ZelarDbContext database, Guid patientId, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var since = now - DoneRetention;
        return ReadAsync(
            database,
            database.ShoppingItems.Where(item => item.PatientId == patientId
                && (item.Status == ShoppingStatus.Open || item.Status == ShoppingStatus.Claimed
                    || (item.Status == ShoppingStatus.Done && item.DoneAt >= since))),
            cancellationToken);
    }

    /// <summary>Todos, menos as linhas dos ids repetidos, que só existem para a fila do aparelho.</summary>
    public static Task<SupplyResponse[]> ExportAsync(
        ZelarDbContext database, Guid patientId, CancellationToken cancellationToken) =>
        ReadAsync(
            database,
            database.ShoppingItems.Where(item => item.PatientId == patientId && item.MergedIntoId == null),
            cancellationToken);

    public static async Task<SupplyResponse> ResponseAsync(
        ZelarDbContext database, ShoppingItem item, CancellationToken cancellationToken) =>
        (await ReadAsync(database, database.ShoppingItems.Where(entity => entity.Id == item.Id), cancellationToken))[0];

    /// <summary>Os que faltam antes dos encerrados; entre eles, urgentes primeiro e depois os mais antigos.</summary>
    private static async Task<SupplyResponse[]> ReadAsync(
        ZelarDbContext database, IQueryable<ShoppingItem> items, CancellationToken cancellationToken)
    {
        var rows = await items.AsNoTracking()
            .OrderBy(item => item.Status != ShoppingStatus.Open && item.Status != ShoppingStatus.Claimed)
            .ThenByDescending(item => item.Urgent).ThenBy(item => item.CreatedAt).ThenBy(item => item.Id)
            .ToListAsync(cancellationToken);
        var userIds = rows
            .SelectMany(item => new[] { item.CreatedByUserId, item.ClaimedByUserId, item.DoneByUserId })
            .OfType<Guid>().Distinct().ToList();
        var names = await database.Users.Where(user => userIds.Contains(user.Id))
            .ToDictionaryAsync(user => user.Id, user => user.Name, cancellationToken);
        return
        [
            .. rows.Select(item => new SupplyResponse(
                item.Id, item.PatientId, item.Title, item.Quantity, item.Notes, item.Urgent, item.MedicationId,
                item.Status, Claim(item.ClaimedByUserId, item.ClaimedAt, names),
                Claim(item.DoneByUserId, item.DoneAt, names),
                new(item.CreatedByUserId, names[item.CreatedByUserId], item.CreatedVia), item.CreatedAt,
                item.Version)),
        ];
    }

    private static SupplyClaim? Claim(Guid? userId, DateTimeOffset? at, Dictionary<Guid, string> names) =>
        userId is { } id ? new(id, names[id], at!.Value) : null;
}
