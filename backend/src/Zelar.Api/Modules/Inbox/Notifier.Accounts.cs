using Zelar.Api.Data;
using Zelar.Api.Modules.Records;
using Zelar.Api.Modules.Team;

namespace Zelar.Api.Modules.Inbox;

public static partial class Notifier
{
    /// <summary>"Novo relato" ao responsável, sem nada do que foi contado (contrato 6).</summary>
    public static async Task AccountSavedAsync(
        ZelarDbContext database, Account account, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var name = await NameAsync(database, account.AuthorUserId, cancellationToken);
        await NotifyAsync(
            database,
            new(account.PatientId, InboxKind.PrivateNote, SubjectTypes.Account, account.Id.ToString(),
                $"private_note:{account.Id}", "Novo relato", $"Registrado por {name}", account.CreatedAt),
            await MembersAsync(
                database, account.PatientId, account.AuthorUserId, cancellationToken, Role.Responsible),
            now, cancellationToken);
    }
}
