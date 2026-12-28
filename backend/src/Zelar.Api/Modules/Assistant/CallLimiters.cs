using System.Collections.Concurrent;
using Microsoft.Extensions.Options;
using Zelar.Api.Common;

namespace Zelar.Api.Modules.Assistant;

/// <summary>Teto de chamadas pagas por pessoa. Em memória, então vale por instância.</summary>
public abstract class CallLimiter(TimeProvider clock, int limit, TimeSpan window, string message)
{
    private readonly ConcurrentDictionary<Guid, Queue<DateTimeOffset>> _calls = new();

    public void Take(Guid userId)
    {
        var calls = _calls.GetOrAdd(userId, _ => new());
        var now = clock.GetUtcNow();
        lock (calls)
        {
            while (calls.TryPeek(out var oldest) && oldest <= now - window)
            {
                calls.Dequeue();
            }

            if (calls.Count >= limit)
            {
                throw new ApiError(429, "rate_limited", message);
            }

            calls.Enqueue(now);
        }
    }
}

public class SummaryLimiter(TimeProvider clock) : CallLimiter(
    clock, 5, TimeSpan.FromMinutes(10), "Muitos resumos seguidos. Tente de novo em alguns minutos.");

/// <summary>
/// O limite diário do assistente, mas contado à parte: ditar um motivo não gasta mensagem. Cada pausa da fala é uma
/// chamada, então vale por alguns trechos em cada ditado.
/// </summary>
public class TranscriptionLimiter(TimeProvider clock, IOptions<AiOptions> options) : CallLimiter(
    clock, options.Value.DailyLimit * PartsPerDictation, TimeSpan.FromDays(1),
    "Você chegou ao limite de ditados de hoje. Escreva o texto.")
{
    public const int PartsPerDictation = 5;
}
