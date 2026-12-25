using Zelar.Api.Common;

namespace Zelar.Api.Modules.Reports;

/// <summary>A geração é síncrona e usa memória: poucas por vez, e ninguém fica na fila indefinidamente.</summary>
public class ReportPdfQueue
{
    private readonly SemaphoreSlim _turns = new(2);

    public TimeSpan MaxWait { get; set; } = TimeSpan.FromSeconds(10);

    /// <returns>A vez, devolvida ao ser descartada.</returns>
    public async Task<IDisposable> EnterAsync(CancellationToken cancellationToken) =>
        await _turns.WaitAsync(MaxWait, cancellationToken)
            ? new Turn(_turns)
            : throw new ApiError(503, "busy", "Muitos PDFs agora. Tente de novo.");

    private sealed class Turn(SemaphoreSlim turns) : IDisposable
    {
        public void Dispose() => turns.Release();
    }
}
