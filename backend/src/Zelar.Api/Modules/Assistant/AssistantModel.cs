using Anthropic;
using Anthropic.Models.Beta.Messages;
using Microsoft.Extensions.Options;
using Zelar.Api.Common;

namespace Zelar.Api.Modules.Assistant;

public class AiOptions
{
    public string Model { get; set; } = "claude-opus-5-6";
    public string? ApiKey { get; set; }
    public Effort Effort { get; set; } = Effort.Medium;
    public int DailyLimit { get; set; } = 100;
}

public interface IAssistantModel
{
    Task<BetaMessage> CreateAsync(MessageCreateParams request, CancellationToken cancellationToken);
}

public sealed class ClaudeModel(IOptions<AiOptions> options) : IAssistantModel
{
    private readonly AnthropicClient? _client = string.IsNullOrWhiteSpace(options.Value.ApiKey)
        ? null
        : new() { ApiKey = options.Value.ApiKey, MaxRetries = 1, Timeout = TimeSpan.FromSeconds(60) };

    public Task<BetaMessage> CreateAsync(MessageCreateParams request, CancellationToken cancellationToken) =>
        _client?.Beta.Messages.Create(request, cancellationToken) ?? throw AssistantErrors.Unavailable();
}
