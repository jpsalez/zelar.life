using System.Text.Json;
using Zelar.Api.Data;
using Zelar.Api.Modules.Records;

namespace Zelar.Api.Modules.Assistant.Tools;

public class SaveAccountTool(ZelarDbContext database, AgentWrites writes) : IAssistantTool
{
    public const string ToolName = "save_account";

    public string Name => ToolName;

    public string Description =>
        "Anota um relato de situação desagradável que a pessoa quer deixar registrado. Só ela e o responsável veem.";

    public IReadOnlyDictionary<string, JsonElement> Parameters { get; } = new Dictionary<string, JsonElement>
    {
        ["what"] = ToolInput.Described("O que houve, com as palavras da pessoa, sem reescrever nem julgar."),
        ["occurredAt"] = ToolInput.Described("Quando houve, AAAA-MM-DD HH:mm; vazio para agora."),
        ["involved"] = ToolInput.Described("Quem estava envolvido, se a pessoa disse."),
    };

    public Task<ToolOutcome> ExecuteAsync(ToolCall call, CancellationToken cancellationToken) =>
        writes.SaveAsync(
            call, Name,
            async (writing, token) =>
            {
                var text = new AccountText(
                    call.Text("what").Trim(), call.Moment("occurredAt", writing.Patient.TimeZone) ?? writing.Now,
                    call.Optional("involved"));
                await AccountRules.AddAsync(
                    database, call.UserId, call.PatientId, writing.NewId, text, writing.Now, token);
                return new("create", nameof(Account), writing.NewId);
            },
            cancellationToken);
}
