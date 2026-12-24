using Zelar.Api.Common;
using Zelar.Api.Data;
using Zelar.Api.Modules.Inbox;

namespace Zelar.Api.Jobs;

/// <summary>Acorda o envio logo depois do commit de quem não pode esperar a próxima volta.</summary>
public sealed class DeliveryBell : IDisposable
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

    public void Dispose() => _rang.Dispose();
}

/// <summary>Envio de push e SMS, à parte do laço dos avisos para a emergência não esperar por ele.</summary>
public class DeliveryDispatcher(
    IServiceScopeFactory scopes, IPushSender push, ISmsSender sms, DeliveryBell bell, TimeProvider clock,
    ILogger<DeliveryDispatcher> logger)
    : BackgroundService
{
    private static readonly TimeSpan Interval = TimeSpan.FromSeconds(10);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await using var scope = scopes.CreateAsyncScope();
                var database = scope.ServiceProvider.GetRequiredService<ZelarDbContext>();
                await PushOutbox.SendDueAsync(database, push, clock, logger, stoppingToken);
                await SmsOutbox.SendDueAsync(database, sms, clock, logger, stoppingToken);
            }
            catch (Exception exception) when (!stoppingToken.IsCancellationRequested)
            {
                logger.LogError(exception, "Falha no envio dos avisos.");
            }

            await bell.WaitAsync(Interval, stoppingToken);
        }
    }
}
