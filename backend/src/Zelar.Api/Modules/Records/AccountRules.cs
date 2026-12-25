using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Zelar.Api.Common;
using Zelar.Api.Data;
using Zelar.Api.Modules.Inbox;
using Zelar.Api.Modules.Reports;

namespace Zelar.Api.Modules.Records;

/// <summary>
/// As escritas e leituras de relato. Só o autor escreve, até 24 horas depois de contar (contrato 3.11). Chamadas com
/// o paciente travado; quem chama grava.
/// </summary>
public static class AccountRules
{
    private const int MaxWhatLength = 2000;
    private const int MaxInvolvedLength = 200;
    private static readonly TimeSpan AuthorWindow = TimeSpan.FromHours(24);

    public static async Task<Account> AddAsync(
        ZelarDbContext database, Guid userId, Guid patientId, Guid accountId, AccountText text,
        DateTimeOffset now, CancellationToken cancellationToken)
    {
        await PatientAccess.RequireConsentAsync(database, patientId, cancellationToken);
        Check(text, now);
        var account = new Account
        {
            Id = accountId,
            PatientId = patientId,
            AuthorUserId = userId,
            What = text.What,
            OccurredAt = text.OccurredAt.ToUniversalTime(),
            Involved = text.Involved,
            CreatedAt = now,
            UpdatedAt = now,
        };
        database.Add(account);
        await Notifier.AccountSavedAsync(database, account, now, cancellationToken);
        return account;
    }

    /// <summary>O próprio relato, se ainda dá para mudá-lo.</summary>
    /// <param name="code">O erro quando o prazo acabou.</param>
    public static async Task<Account> OwnAsync(
        ZelarDbContext database, Guid userId, Guid patientId, Guid accountId, string code, DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        var account = await database.Accounts.SingleOrDefaultAsync(
            entity => entity.Id == accountId && entity.PatientId == patientId && entity.AuthorUserId == userId,
            cancellationToken) ?? throw ApiError.NotFound();
        if (now - account.CreatedAt > AuthorWindow)
        {
            throw new ApiError(409, code, "Depois de 24 horas, o relato não pode mais ser mudado.");
        }

        await PatientAccess.RequireConsentAsync(database, patientId, cancellationToken);
        return account;
    }

    public static AccountText TextOf(Account account) => new(account.What, account.OccurredAt, account.Involved);

    public static async Task UpdateAsync(
        ZelarDbContext database, Account account, AccountText text, DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        if (account.DeletedAt is not null)
        {
            throw ApiError.NotFound();
        }

        Check(text, now);
        account.Previous = JsonSerializer.Serialize(TextOf(account), ApiJson.Options);
        await WriteAsync(database, account, text, now, cancellationToken);
    }

    /// <summary>Volta ao texto de antes da última correção; só há um passo guardado.</summary>
    public static async Task RevertAsync(
        ZelarDbContext database, Account account, DateTimeOffset now, CancellationToken cancellationToken)
    {
        if (account.DeletedAt is not null)
        {
            return;
        }

        var previous = account.Previous
            ?? throw new ApiError(409, "conflict", "Não dá mais para desfazer. Peça para corrigir o relato.");
        var text = JsonSerializer.Deserialize<AccountText>(previous, ApiJson.Options)!;
        await WriteAsync(database, account, text, now, cancellationToken);
        account.Previous = null;
    }

    public static async Task DeleteAsync(
        ZelarDbContext database, Account account, DateTimeOffset now, CancellationToken cancellationToken)
    {
        if (account.DeletedAt is not null)
        {
            return;
        }

        (account.DeletedAt, account.UpdatedAt, account.Previous) = (now, now, null);
        await ReportQuotes.UnmarkAsync(database, account, cancellationToken);
        await Notifier.RetractAsync(
            database, SubjectTypes.Account, account.Id.ToString(), InboxKind.PrivateNote, cancellationToken);
    }

    public static async Task RestoreAsync(
        ZelarDbContext database, Account account, DateTimeOffset now, CancellationToken cancellationToken)
    {
        if (account.DeletedAt is null)
        {
            return;
        }

        (account.DeletedAt, account.UpdatedAt) = (null, now);
        await Notifier.AccountSavedAsync(database, account, now, cancellationToken);
    }

    /// <summary>Os não apagados, em ordem do fato. Sem autor, os de todos: só o responsável pode pedir.</summary>
    public static Task<AccountResponse[]> ListAsync(
        ZelarDbContext database, Guid patientId, Guid? authorId, DateTimeOffset? start, DateTimeOffset? end,
        CancellationToken cancellationToken) =>
        (from account in database.Accounts
         where account.PatientId == patientId && account.DeletedAt == null
             && (authorId == null || account.AuthorUserId == authorId)
             && (start == null || account.OccurredAt >= start) && (end == null || account.OccurredAt < end)
         join user in database.Users on account.AuthorUserId equals user.Id
         orderby account.OccurredAt, account.Id
         select new AccountResponse(
             account.Id, account.PatientId, account.What, account.OccurredAt, account.Involved, user.Name,
             account.CreatedAt))
        .ToArrayAsync(cancellationToken);

    /// <summary>
    /// Passado o prazo, nada se desfaz: o texto de antes e o dos apagados não têm por que ficar.
    /// </summary>
    public static Task PurgeTextAsync(
        ZelarDbContext database, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var cutoff = now - AuthorWindow;
        return database.Accounts
            .Where(account => account.CreatedAt < cutoff && (account.Previous != null
                || (account.DeletedAt != null && (account.What != "" || account.Involved != null))))
            .ExecuteUpdateAsync(
                set => set
                    .SetProperty(account => account.Previous, (string?)null)
                    .SetProperty(account => account.What, account => account.DeletedAt == null ? account.What : "")
                    .SetProperty(
                        account => account.Involved,
                        account => account.DeletedAt == null ? account.Involved : null),
                cancellationToken);
    }

    private static Task WriteAsync(
        ZelarDbContext database, Account account, AccountText text, DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        account.What = text.What;
        account.OccurredAt = text.OccurredAt.ToUniversalTime();
        account.Involved = text.Involved;
        account.UpdatedAt = now;
        return ReportQuotes.UnmarkAsync(database, account, cancellationToken);
    }

    private static void Check(AccountText text, DateTimeOffset now)
    {
        if (string.IsNullOrWhiteSpace(text.What))
        {
            throw RecordRules.Invalid("Conte o que houve.");
        }

        RecordRules.CheckLength(text.What, MaxWhatLength);
        RecordRules.CheckLength(text.Involved, MaxInvolvedLength);
        RecordRules.CheckTimes(text.OccurredAt, now);
    }
}
