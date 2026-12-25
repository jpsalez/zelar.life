using System.Text.RegularExpressions;
using Anthropic.Models.Beta.Messages;
using Zelar.Api.Modules.Assistant;

namespace Zelar.Tests;

public record ModelUsage(string Model, long Input, long Output, long CacheRead, long CacheWrite);

/// <summary>Guarda o uso de tokens e as ferramentas pedidas em cada resposta do modelo de um caso.</summary>
public sealed class MeteredModel(IAssistantModel model) : IAssistantModel
{
    private const int MaxErrorLength = 500;

    public List<ModelUsage> Calls { get; } = [];

    public List<string> Tools { get; } = [];

    /// <summary>O tipo e a mensagem de cada chamada que falhou.</summary>
    public List<string> Errors { get; } = [];

    /// <summary>Uma resposta de roteiro para a preparação, que não conta.</summary>
    public BetaMessage? Scripted { get; set; }

    public async Task<BetaMessage> CreateAsync(
        MessageCreateParams request, CancellationToken cancellationToken, TimeSpan? timeout = null)
    {
        if (Scripted is { } scripted)
        {
            Scripted = null;
            return scripted;
        }

        BetaMessage response;
        try
        {
            response = await model.CreateAsync(request, cancellationToken, timeout);
        }
        catch (Exception exception)
        {
            Errors.Add(Describe(exception));
            throw;
        }

        var usage = response.Usage;
        Calls.Add(new(
            response.Model.Raw(), usage.InputTokens, usage.OutputTokens, usage.CacheReadInputTokens ?? 0,
            usage.CacheCreationInputTokens ?? 0));
        foreach (var block in response.Content)
        {
            if (block.TryPickToolUse(out var use))
            {
                Tools.Add(use.Name);
            }
        }

        return response;
    }

    /// <summary>
    /// A mensagem de um erro do SDK traz o status e o erro que a API devolveu, não a chave nem o pedido. Cortada por
    /// garantia, porque o erro pode citar um trecho do que foi enviado.
    /// </summary>
    private static string Describe(Exception exception)
    {
        var message = Regex.Replace(exception.Message, @"sk-ant-[\w-]+", "***").ReplaceLineEndings(" ");
        return $"{exception.GetType().Name}: {message[..Math.Min(message.Length, MaxErrorLength)]}";
    }
}
