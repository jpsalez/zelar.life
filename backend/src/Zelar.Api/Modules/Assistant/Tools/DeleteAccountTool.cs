using System.Text.Json;
using Zelar.Api.Common;
using Zelar.Api.Data;
using Zelar.Api.Modules.Records;

namespace Zelar.Api.Modules.Assistant.Tools;

public class DeleteAccountTool(ZelarDbContext database, AgentWrites writes) : IAssistantTool
{
    public const string ToolName = "delete_account";

    public string Name => ToolName;

    public string Description => "Apaga um relato da própria pessoa, até 24 horas depois.";

    public IReadOnlyDictionary<string, JsonElement> Parameters { get; } = new Dictionary<string, JsonElement>
    {
        ["accountId"] = ToolInput.Described("O id do relato, de get_my_accounts."),
    };

    public Task<ToolOutcome> ExecuteAsync(ToolCall call, CancellationToken cancellationToken) =>
        writes.SaveAsync(
            call, Name,
            async (writing, token) =>
            {
                var account = await AccountRules.OwnAsync(
                    database, call.UserId, call.PatientId, call.Id("accountId"), "correction_window_closed",
                    writing.Now, token);
                if (account.DeletedAt is not null)
                {
                    throw ApiError.NotFound();
                }

                await AccountRules.DeleteAsync(database, account, writing.Now, token);
                return new("delete", nameof(Account), account.Id);
            },
            cancellationToken);
}
