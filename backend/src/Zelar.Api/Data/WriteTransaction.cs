using Microsoft.EntityFrameworkCore.Storage;

namespace Zelar.Api.Data;

/// <summary>A transação de uma regra que escreve, própria ou a que quem chamou já abriu.</summary>
public sealed class WriteTransaction(IDbContextTransaction? owned) : IAsyncDisposable
{
    /// <summary>Dentro de outra transação não grava nada: quem a abriu é que decide.</summary>
    public Task CommitAsync(CancellationToken cancellationToken) =>
        owned?.CommitAsync(cancellationToken) ?? Task.CompletedTask;

    public ValueTask DisposeAsync() => owned?.DisposeAsync() ?? ValueTask.CompletedTask;
}

public static class WriteTransactions
{
    /// <summary>
    /// Deixa o assistente ensaiar uma regra (e desfazer) ou gravar junto a ação dele.
    /// </summary>
    public static async Task<WriteTransaction> BeginOrJoinAsync(
        this ZelarDbContext database, CancellationToken cancellationToken) =>
        new(database.Database.CurrentTransaction is null
            ? await database.Database.BeginTransactionAsync(cancellationToken)
            : null);
}
