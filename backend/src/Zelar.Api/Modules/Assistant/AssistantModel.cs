using Anthropic;
using Anthropic.Exceptions;
using Anthropic.Models.Beta.Messages;
using Microsoft.Extensions.Options;
using Zelar.Api.Common;

namespace Zelar.Api.Modules.Assistant;

public class AiOptions
{
    /// <summary>O da conversa. Precisa aceitar mais de 20 ferramentas <c>strict</c>: posterior ao 5.5.</summary>
    public string Model { get; set; } = "claude-sonnet-5-6";
    public string PrescriptionModel { get; set; } = "claude-opus-5-6";
    public string ReportModel { get; set; } = "claude-sonnet-5-6";
    public string HandoffModel { get; set; } = "claude-haiku-5-5";
    public string? ApiKey { get; set; }
    public Effort Effort { get; set; } = Effort.Medium;
    public int DailyLimit { get; set; } = 100;

    /// <summary>O gasto de todas as pessoas somado, em 24 horas.</summary>
    public decimal DailyBudgetUsd { get; set; } = 2m;
}

public interface IAssistantModel
{
    /// <param name="timeout">Para a chamada que demora mais que a da conversa.</param>
    Task<BetaMessage> CreateAsync(
        MessageCreateParams request, CancellationToken cancellationToken, TimeSpan? timeout = null);
}

public sealed class ClaudeModel(IOptions<AiOptions> options, DailyBudget budget) : IAssistantModel
{
    private readonly AnthropicClient? _client = string.IsNullOrWhiteSpace(options.Value.ApiKey)
        ? null
        : new() { ApiKey = options.Value.ApiKey, MaxRetries = 1, Timeout = TimeSpan.FromSeconds(60) };

    public async Task<BetaMessage> CreateAsync(
        MessageCreateParams request, CancellationToken cancellationToken, TimeSpan? timeout = null)
    {
        var client = _client ?? throw AssistantErrors.Unavailable();
        budget.Require();
        var messages = timeout is null
            ? client.Beta.Messages
            : client.WithOptions(current => current with { Timeout = timeout }).Beta.Messages;
        var response = await messages.Create(request, cancellationToken);
        budget.Add(response);
        return response;
    }
}

public static class AssistantModelCalls
{
    /// <summary>
    /// Uma chamada isolada, fora da conversa: a falha vai ao log sem conteúdo e vira <c>ai_unavailable</c>.
    /// </summary>
    public static async Task<BetaMessage> AskAsync(
        this IAssistantModel model, MessageCreateParams request, ILogger logger, string purpose, Guid patientId,
        CancellationToken cancellationToken, TimeSpan? timeout = null)
    {
        try
        {
            return await model.CreateAsync(request, cancellationToken, timeout);
        }
        catch (Exception exception) when (exception is AnthropicException or OperationCanceledException)
        {
            logger.LogWarning(
                "Falha do modelo ({Purpose}) no paciente {PatientId}: {Exception}, pedido {RequestId}",
                purpose, patientId, exception.GetType().Name, (exception as AnthropicApiException)?.RequestID);
            throw AssistantErrors.Unavailable();
        }
    }
}
