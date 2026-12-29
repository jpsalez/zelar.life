using Zelar.Api.Common;
using Zelar.Api.Data;
using Zelar.Api.Modules.Inbox;

namespace Zelar.Api.Jobs;

/// <summary>
/// Envio de push e de e-mail, à parte das tarefas agendadas para a emergência não esperar por elas, e um à parte do
/// outro para um servidor de e-mail lento não segurar os alarmes.
/// </summary>
public class DeliveryDispatcher(
    IServiceScopeFactory scopes, IPushSender push, IEmailSender email, IConfiguration configuration,
    PushBell pushBell, EmailBell emailBell, TimeProvider clock, ILogger<DeliveryDispatcher> logger)
    : BackgroundService
{
    protected override Task ExecuteAsync(CancellationToken stoppingToken) => Task.WhenAll(
        RunAsync(
            DeliveryChannel.Push, pushBell,
            database => PushOutbox.SendDueAsync(database, push, clock, logger, stoppingToken), stoppingToken),
        RunAsync(
            DeliveryChannel.Email, emailBell,
            database => EmailOutbox.SendDueAsync(
                database, email, configuration["App:WebUrl"], clock, logger, stoppingToken),
            stoppingToken));

    private async Task RunAsync(
        DeliveryChannel channel, Bell bell, Func<ZelarDbContext, Task> send, CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            var sleep = Schedule.Retry;
            try
            {
                await using var scope = scopes.CreateAsyncScope();
                var database = scope.ServiceProvider.GetRequiredService<ZelarDbContext>();
                await send(database);
                sleep = Schedule.SleepUntil(
                    await DeliveryQueue.NextAttemptAsync(database, channel, stoppingToken), clock.GetUtcNow());
            }
            catch (Exception exception) when (!stoppingToken.IsCancellationRequested)
            {
                logger.LogError(exception, "Falha no envio dos avisos ({Channel}).", channel);
            }

            await bell.WaitAsync(sleep, stoppingToken);
        }
    }
}
