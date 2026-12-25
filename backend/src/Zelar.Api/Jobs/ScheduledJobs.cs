using Zelar.Api.Common;
using Zelar.Api.Data;
using Zelar.Api.Modules.Emergency;
using Zelar.Api.Modules.Inbox;
using Zelar.Api.Modules.Patients;
using Zelar.Api.Modules.Records;
using Zelar.Api.Modules.Shifts;

namespace Zelar.Api.Jobs;

/// <summary>Laço único dos trabalhos agendados. Cada um precisa poder rodar duas vezes sem repetir o efeito.</summary>
public class ScheduledJobs(
    IServiceScopeFactory scopes, IFileStore files, DeliveryBell bell, TimeProvider clock,
    ILogger<ScheduledJobs> logger)
    : BackgroundService
{
    private static readonly TimeSpan Interval = TimeSpan.FromSeconds(30);

    public async Task RunAsync(CancellationToken cancellationToken)
    {
        await using var scope = scopes.CreateAsyncScope();
        var database = scope.ServiceProvider.GetRequiredService<ZelarDbContext>();
        // Primeiro: é o único com os minutos contados.
        if (await EmergencyEscalation.RunAsync(database, clock.GetUtcNow(), logger, cancellationToken))
        {
            bell.Ring();
        }

        await PatientDataEndpoints.PurgeDueAsync(database, files, clock.GetUtcNow(), logger, cancellationToken);
        await ShiftJobs.RunAsync(database, clock.GetUtcNow(), logger, cancellationToken);
        // Depois das transições de turno, para avisar já sobre o que elas deixaram.
        await TimedNoticeJobs.RunAsync(database, clock.GetUtcNow(), logger, cancellationToken);
        await DeliveryQueue.PurgeAsync(database, clock.GetUtcNow(), cancellationToken);
        await AssistantJobs.PurgeAsync(database, clock.GetUtcNow(), cancellationToken);
        await AccountRules.PurgeTextAsync(database, clock.GetUtcNow(), cancellationToken);
        await ReportJobs.PurgeAsync(database, clock.GetUtcNow(), cancellationToken);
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
