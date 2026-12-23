using Zelar.Api.Data;
using Zelar.Api.Modules.Patients;

namespace Zelar.Api.Jobs;

/// <summary>Laço único dos trabalhos agendados. Cada um precisa poder rodar duas vezes sem repetir o efeito.</summary>
public class ScheduledJobs(IServiceScopeFactory scopes, TimeProvider clock, ILogger<ScheduledJobs> logger)
    : BackgroundService
{
    private static readonly TimeSpan Interval = TimeSpan.FromSeconds(30);

    public async Task RunAsync(CancellationToken cancellationToken)
    {
        await using var scope = scopes.CreateAsyncScope();
        var database = scope.ServiceProvider.GetRequiredService<ZelarDbContext>();
        await PatientDataEndpoints.PurgeDueAsync(database, clock.GetUtcNow(), cancellationToken);
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(Interval, clock);
        do
        {
            // Uma falha passageira (banco fora) não pode derrubar a API; a próxima rodada tenta de novo.
            try
            {
                await RunAsync(stoppingToken);
            }
            catch (Exception exception) when (!stoppingToken.IsCancellationRequested)
            {
                logger.LogError(exception, "Falha nas tarefas agendadas.");
            }
        }
        while (await timer.WaitForNextTickAsync(stoppingToken));
    }
}
