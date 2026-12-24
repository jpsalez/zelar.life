using System.Text.Json;
using Zelar.Api.Common;
using Zelar.Api.Data;
using Zelar.Api.Modules.Records;

namespace Zelar.Api.Modules.Assistant.Tools;

public class AskChoiceTool(ZelarDbContext database) : IAssistantTool
{
    private const int MinOptions = 2;
    private const int MaxOptions = 6;
    private const int MaxQuestionLength = 300;
    private const int MaxOptionLength = 100;

    public string Name => "ask_choice";

    public string Description =>
        "Pergunta com opções para a pessoa tocar, quando há dúvida entre poucas respostas. Encerra a sua resposta.";

    public IReadOnlyDictionary<string, JsonElement> Parameters { get; } = new Dictionary<string, JsonElement>
    {
        ["question"] = ToolInput.Schema(new { type = "string" }),
        ["options"] = ToolInput.Schema(new
        {
            type = "array",
            description = $"De {MinOptions} a {MaxOptions} respostas curtas e diferentes.",
            items = new { type = "string" },
        }),
    };

    public async Task<ToolOutcome> ExecuteAsync(ToolCall call, CancellationToken cancellationToken)
    {
        await PatientAccess.RequireAsync(
            database, call.UserId, call.PatientId, Permission.View, cancellationToken);
        var question = call.Text("question").Trim();
        var options = call.Texts("options").Select(option => option.Trim()).Distinct().ToArray();
        if (question.Length == 0 || options.Any(option => option.Length == 0)
            || options.Length is < MinOptions or > MaxOptions)
        {
            throw RecordRules.Invalid($"Faça a pergunta com {MinOptions} a {MaxOptions} opções diferentes.");
        }

        if (question.Length > MaxQuestionLength || options.Any(option => option.Length > MaxOptionLength))
        {
            throw RecordRules.Invalid(
                $"Use até {MaxQuestionLength} caracteres na pergunta e {MaxOptionLength} em cada opção.");
        }

        return new("Pergunta mostrada; a resposta vem na próxima mensagem.")
        {
            Closing = new()
            {
                Text = "Preciso confirmar uma coisa.",
                Kind = ReplyKind.Choice,
                Question = question,
                Options = options,
            },
        };
    }
}
