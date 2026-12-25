using System.Collections.Concurrent;
using Zelar.Api.Common;
using Zelar.Api.Modules.Assistant;

namespace Zelar.Api.Modules.Reports;

/// <summary>Um relatório é uma consulta pesada e, com IA, uma chamada paga. Em memória: vale por instância.</summary>
public class ReportLimiter(TimeProvider clock) : CallLimiter(
    clock, 20, TimeSpan.FromMinutes(10), "Muitos relatórios seguidos. Tente de novo em alguns minutos.")
{
    private readonly ConcurrentDictionary<Guid, byte> _generating = new();

    /// <summary>O reenvio que chega com a geração em curso não paga outra chamada.</summary>
    public IDisposable? Start(Guid? reportId)
    {
        if (reportId is not { } id)
        {
            return null;
        }

        return _generating.TryAdd(id, 0)
            ? new Generation(_generating, id)
            : throw new ApiError(409, "in_progress", "Este relatório ainda está sendo gerado.");
    }

    private sealed class Generation(ConcurrentDictionary<Guid, byte> generating, Guid id) : IDisposable
    {
        public void Dispose() => generating.TryRemove(id, out _);
    }
}
