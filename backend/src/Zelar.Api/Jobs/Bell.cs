namespace Zelar.Api.Jobs;

/// <summary>Acorda um trabalho em segundo plano antes da próxima hora marcada dele.</summary>
public abstract class Bell : IDisposable
{
    private readonly SemaphoreSlim _rang = new(0, 1);

    public void Ring()
    {
        try
        {
            _rang.Release();
        }
        catch (SemaphoreFullException)
        {
            // Já há um toque esperando.
        }
    }

    /// <returns>Se tocou antes do prazo.</returns>
    public Task<bool> WaitAsync(TimeSpan timeout, CancellationToken cancellationToken) =>
        _rang.WaitAsync(timeout, cancellationToken);

    public void Dispose()
    {
        _rang.Dispose();
        GC.SuppressFinalize(this);
    }
}

/// <summary>Tocado também logo depois do commit de uma emergência, sem depender do anúncio do banco.</summary>
public sealed class PushBell : Bell;

public sealed class EmailBell : Bell;

public sealed class ScheduleBell : Bell;
