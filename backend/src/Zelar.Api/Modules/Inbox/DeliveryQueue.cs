using Microsoft.EntityFrameworkCore;
using Zelar.Api.Data;

namespace Zelar.Api.Modules.Inbox;

/// <summary>
/// A fila dos envios para fora do app, que saem sem transação aberta. Cada um é reservado por um prazo antes de
/// sair: outra instância não o pega, e uma queda no meio só o atrasa.
/// </summary>
public static class DeliveryQueue
{
    private static readonly TimeSpan Lease = TimeSpan.FromMinutes(2);
    private static readonly TimeSpan Retention = TimeSpan.FromDays(30);

    /// <summary>Emergência primeiro.</summary>
    /// <param name="count">Quantos cabem na reserva, se todos demorarem o máximo.</param>
    public static Task<List<Guid>> ClaimAsync(
        ZelarDbContext database, DeliveryChannel channel, int count, DateTimeOffset now,
        CancellationToken cancellationToken) =>
        database.Database.SqlQuery<Guid>($"""
            UPDATE "Deliveries" SET "NextAttemptAt" = {now + Lease}, "Attempts" = "Attempts" + 1
            WHERE "Id" IN (
                SELECT delivery."Id" FROM "Deliveries" AS delivery
                JOIN "InboxItems" AS item ON item."Id" = delivery."InboxItemId"
                WHERE delivery."Channel" = {channel.ToString()} AND delivery."Status" = 'Queued'
                    AND delivery."NextAttemptAt" <= {now}
                ORDER BY item."Kind" = 'Emergency' DESC, delivery."NextAttemptAt"
                LIMIT {count}
                FOR UPDATE OF delivery SKIP LOCKED)
            RETURNING "Id" AS "Value"
            """).ToListAsync(cancellationToken);

    public static Task<DateTimeOffset?> NextAttemptAsync(
        ZelarDbContext database, DeliveryChannel channel, CancellationToken cancellationToken) =>
        database.Deliveries
            .Where(delivery => delivery.Status == DeliveryStatus.Queued && delivery.Channel == channel)
            .MinAsync(delivery => (DateTimeOffset?)delivery.NextAttemptAt, cancellationToken);

    /// <summary>
    /// Uma tentativa de envio. <paramref name="send"/> devolve o motivo de uma recusa definitiva; exceção é falha
    /// passageira, repetida até o limite.
    /// </summary>
    public static async Task AttemptAsync(
        ZelarDbContext database, Delivery delivery, Func<Task<string?>> send, int maxAttempts, TimeSpan retryIn,
        TimeProvider clock, ILogger logger, CancellationToken cancellationToken)
    {
        try
        {
            var rejection = await send();
            var (status, sentAt) = rejection is null
                ? (DeliveryStatus.Sent, clock.GetUtcNow())
                : (DeliveryStatus.Failed, default(DateTimeOffset?));
            await FinishAsync(database, delivery.Id, status, sentAt, rejection, cancellationToken);
        }
        catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
        {
            // Só o tipo: a mensagem do provedor pode trazer o token, o telefone ou o texto.
            var error = exception.GetType().Name;
            logger.LogWarning("Falha no envio {DeliveryId}: {Error}", delivery.Id, error);
            if (delivery.Attempts >= maxAttempts)
            {
                await FinishAsync(database, delivery.Id, DeliveryStatus.Failed, null, error, cancellationToken);
                return;
            }

            var nextAttempt = clock.GetUtcNow() + retryIn;
            await Queued(database, [delivery.Id]).ExecuteUpdateAsync(
                set => set.SetProperty(entity => entity.NextAttemptAt, nextAttempt)
                    .SetProperty(entity => entity.Error, error),
                cancellationToken);
        }
    }

    public static Task CancelAsync(
        ZelarDbContext database, List<Guid> ids, CancellationToken cancellationToken) =>
        Queued(database, ids).ExecuteUpdateAsync(
            set => set.SetProperty(delivery => delivery.Status, DeliveryStatus.Canceled), cancellationToken);

    /// <summary>Apaga o que já saiu da fila há tempo.</summary>
    public static Task PurgeAsync(
        ZelarDbContext database, DateTimeOffset now, CancellationToken cancellationToken) =>
        database.Deliveries
            .Where(delivery => delivery.Status != DeliveryStatus.Queued && delivery.NextAttemptAt < now - Retention)
            .ExecuteDeleteAsync(cancellationToken);

    private static Task FinishAsync(
        ZelarDbContext database, Guid id, DeliveryStatus status, DateTimeOffset? sentAt, string? error,
        CancellationToken cancellationToken) =>
        Queued(database, [id]).ExecuteUpdateAsync(
            set => set.SetProperty(delivery => delivery.Status, status)
                .SetProperty(delivery => delivery.SentAt, sentAt)
                .SetProperty(delivery => delivery.Error, error),
            cancellationToken);

    // O que foi cancelado enquanto saía continua cancelado.
    private static IQueryable<Delivery> Queued(ZelarDbContext database, List<Guid> ids) =>
        database.Deliveries.Where(delivery => ids.Contains(delivery.Id) && delivery.Status == DeliveryStatus.Queued);
}
