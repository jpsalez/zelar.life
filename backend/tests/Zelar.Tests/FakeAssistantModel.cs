using System.Collections.Concurrent;
using System.Text.Json;
using System.Text.Json.Nodes;
using Anthropic.Models.Beta.Messages;
using Zelar.Api.Modules.Assistant;

namespace Zelar.Tests;

/// <summary>Modelo com roteiro: cada chamada consome um passo e guarda o pedido recebido.</summary>
public sealed class FakeAssistantModel : IAssistantModel
{
    private readonly ConcurrentQueue<Func<Task<BetaMessage>>> _script = new();

    public List<JsonNode> Requests { get; } = [];

    public Task<BetaMessage> CreateAsync(
        MessageCreateParams request, CancellationToken cancellationToken, TimeSpan? timeout = null)
    {
        lock (Requests)
        {
            Requests.Add(JsonNode.Parse(JsonSerializer.Serialize(request.RawBodyData))!);
        }

        // Sem roteiro, responde sempre a mesma coisa.
        return _script.TryDequeue(out var step) ? step() : Task.FromResult(Response("end_turn", Text("Certo.")));
    }

    public void Say(string text) => Then(Response("end_turn", Text(text)));

    public void UseTool(params string[] topics) => Then(Response("tool_use", ToolUses(topics)));

    public void Call(string tool, object input) =>
        Then(Response("tool_use", new { type = "tool_use", id = "toolu_0", name = tool, input }));

    public void Stop(string reason, params object[] content) => Then(Response(reason, content));

    public void Then(BetaMessage response) => _script.Enqueue(() => Task.FromResult(response));

    public void Fail(Exception exception) => _script.Enqueue(() => Task.FromException<BetaMessage>(exception));

    /// <summary>A chamada fica esperando até o teste responder.</summary>
    public TaskCompletionSource<BetaMessage> Hold()
    {
        var held = new TaskCompletionSource<BetaMessage>(TaskCreationOptions.RunContinuationsAsynchronously);
        _script.Enqueue(() => held.Task);
        return held;
    }

    public static object Text(string text) => new { type = "text", text };

    public static object[] ToolUses(params string[] topics) =>
    [
        .. topics.Select((topic, index) => new
        {
            type = "tool_use",
            id = $"toolu_{index}",
            name = TestTool.ToolName,
            input = new { topic },
        }),
    ];

    public static BetaMessage Response(string stopReason, params object[] content) => Response(stopReason, 10, content);

    public static BetaMessage Response(string stopReason, int inputTokens, params object[] content) =>
        BetaMessage.FromRawUnchecked(JsonSerializer.SerializeToElement(new
        {
            id = "msg_teste",
            type = "message",
            role = "assistant",
            model = "claude-opus-5-6",
            content,
            stop_reason = stopReason,
            usage = new { input_tokens = inputTokens, output_tokens = 5 },
        }).EnumerateObject().ToDictionary(property => property.Name, property => property.Value));
}

/// <summary>Uma consulta qualquer, para provar o laço; o teste troca o que ela devolve.</summary>
public sealed class TestTool : IAssistantTool
{
    public const string ToolName = "get_note";

    public List<ToolCall> Calls { get; } = [];

    public Func<ToolCall, ToolOutcome> Run { get; set; } = _ => new("""{"note":"Almoçou bem."}""");

    public string Name => ToolName;

    public string Description => "Consulta uma anotação.";

    public IReadOnlyDictionary<string, JsonElement> Parameters { get; } = new Dictionary<string, JsonElement>
    {
        ["topic"] = JsonSerializer.SerializeToElement(new { type = "string" }),
    };

    public Task<ToolOutcome> ExecuteAsync(ToolCall call, CancellationToken cancellationToken)
    {
        Calls.Add(call);
        var outcome = Run(call);
        cancellationToken.ThrowIfCancellationRequested();
        return Task.FromResult(outcome);
    }
}
