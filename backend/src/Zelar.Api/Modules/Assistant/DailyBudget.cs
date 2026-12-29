using Anthropic.Models.Beta.Messages;
using Microsoft.Extensions.Options;

namespace Zelar.Api.Modules.Assistant;

/// <summary>
/// Teto de gasto com o modelo nas últimas 24 horas, somando todas as pessoas. Em memória: vale por instância e zera
/// ao reiniciar. O custo só se sabe depois da resposta: as chamadas em andamento podem passar um pouco dele, e a que
/// vence o prazo não é contada. Por isso o limite no painel do provedor continua necessário.
/// </summary>
public class DailyBudget(TimeProvider clock, IOptions<AiOptions> options, ILogger<DailyBudget> logger)
{
    private static readonly TimeSpan Window = TimeSpan.FromDays(1);

    private readonly Queue<(DateTimeOffset At, decimal Cost)> _spent = new();

    public void Require()
    {
        lock (_spent)
        {
            while (_spent.TryPeek(out var oldest) && oldest.At <= clock.GetUtcNow() - Window)
            {
                _spent.Dequeue();
            }

            if (_spent.Sum(call => call.Cost) < options.Value.DailyBudgetUsd)
            {
                return;
            }
        }

        logger.LogWarning("Teto diário de gasto com a IA atingido (Ai:DailyBudgetUsd).");
        throw AssistantErrors.BudgetReached();
    }

    public void Add(BetaMessage response)
    {
        var usage = response.Usage;
        var cost = ModelPrices.Cost(
            response.Model.Raw(), usage.InputTokens, usage.OutputTokens, usage.CacheReadInputTokens ?? 0,
            usage.CacheCreationInputTokens ?? 0);
        lock (_spent)
        {
            _spent.Enqueue((clock.GetUtcNow(), cost));
        }
    }
}
