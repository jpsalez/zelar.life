using System.Text.Json;
using Zelar.Api.Data;
using Zelar.Api.Modules.Records;

namespace Zelar.Api.Modules.Assistant.Tools;

public class UpdateAccountTool(ZelarDbContext database, AgentWrites writes) : IAssistantTool
{
    public const string ToolName = "update_account";

    public string Name => ToolName;

    public string Description =>
        "Corrige um relato da própria pessoa, até 24 horas depois. O campo vazio fica como está.";

    public IReadOnlyDictionary<string, JsonElement> Parameters { get; } = new Dictionary<string, JsonElement>
    {
        ["accountId"] = ToolInput.Described("O id do relato, de get_my_accounts."),
        ["what"] = ToolInput.Described("O texto novo, com as palavras da pessoa."),
        ["occurredAt"] = ToolInput.Described("AAAA-MM-DD HH:mm."),
        ["involved"] = ToolInput.FreeText,
    };

    public Task<ToolOutcome> ExecuteAsync(ToolCall call, CancellationToken cancellationToken) =>
        writes.SaveAsync(
            call, Name,
            async (writing, token) =>
            {
                var account = await AccountRules.OwnAsync(
                    database, call.UserId, call.PatientId, call.Id("accountId"), "correction_window_closed",
                    writing.Now, token);
                var current = AccountRules.TextOf(account);
                await AccountRules.UpdateAsync(
                    database, account,
                    new(call.Optional("what") ?? current.What,
                        call.Moment("occurredAt", writing.Patient.TimeZone) ?? current.OccurredAt,
                        call.Optional("involved") ?? current.Involved),
                    writing.Now, token);
                return new("update", nameof(Account), account.Id);
            },
            cancellationToken);
}
