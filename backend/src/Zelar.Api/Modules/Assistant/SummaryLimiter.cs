using System.Collections.Concurrent;
using Zelar.Api.Common;

namespace Zelar.Api.Modules.Assistant;

/// <summary>
/// Cada resumo por IA é uma chamada paga: 5 a cada 10 minutos por pessoa. Em memória, então vale por instância.
/// </summary>
public class SummaryLimiter(TimeProvider clock)
{
    private const int Limit = 5;
    private static readonly TimeSpan Window = TimeSpan.FromMinutes(10);
    private readonly ConcurrentDictionary<Guid, Queue<DateTimeOffset>> _calls = new();

    public void Take(Guid userId)
    {
        var calls = _calls.GetOrAdd(userId, _ => new());
        var now = clock.GetUtcNow();
        lock (calls)
        {
            while (calls.TryPeek(out var oldest) && oldest <= now - Window)
            {
                calls.Dequeue();
            }

            if (calls.Count >= Limit)
            {
                throw new ApiError(429, "rate_limited", "Muitos resumos seguidos. Tente de novo em alguns minutos.");
            }

            calls.Enqueue(now);
        }
    }
}
