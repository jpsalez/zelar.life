using Zelar.Api.Common;
using Zelar.Api.Data;
using Zelar.Api.Modules.Auth;
using Zelar.Api.Modules.Emergency;
using Zelar.Api.Modules.Inbox;
using Zelar.Api.Modules.Patients;
using Zelar.Api.Modules.Records;

namespace Zelar.Api.Jobs;

/// <summary>
/// Os trabalhos por horário. Dorme até a próxima hora marcada, e uma mudança num paciente o acorda. Cada trabalho
/// precisa poder rodar duas vezes, inclusive em duas instâncias ao mesmo tempo, sem repetir o efeito.
/// </summary>
public class ScheduledJobs(
    IServiceScopeFactory scopes, IFileStore files, EmailBell email, ScheduleBell bell, TimeProvider clock,
    ILogger<ScheduledJobs> logger)
    : BackgroundService
{
    private static readonly TimeSpan PurgeInterval = TimeSpan.FromHours(1);

    private DateTimeOffset _nextPurge;

    /// <returns>A próxima hora marcada, de qualquer instância.</returns>
    public async Task<DateTimeOffset?> RunAsync(CancellationToken cancellationToken)
    {
        await using var scope = scopes.CreateAsyncScope();
        var database = scope.ServiceProvider.GetRequiredService<ZelarDbContext>();
        bool more;
        do
        {
            // Primeiro, e entre um lote e outro: é o único com os minutos contados.
            if (await EmergencyEscalation.RunAsync(database, clock.GetUtcNow(), logger, cancellationToken))
            {
                email.Ring();
            }

            more = await PatientSchedule.RunDueAsync(database, clock.GetUtcNow(), logger, cancellationToken);
        }
        while (more);

        if (clock.GetUtcNow() >= _nextPurge)
        {
            await PurgeAsync(database, cancellationToken);
            _nextPurge = clock.GetUtcNow() + PurgeInterval;
        }

        DateTimeOffset?[] next =
        [
            await EmergencyEscalation.NextAsync(database, cancellationToken),
            await PatientSchedule.NextAsync(database, cancellationToken),
        ];
        return next.Min();
    }

    private async Task PurgeAsync(ZelarDbContext database, CancellationToken cancellationToken)
    {
        await PatientDataEndpoints.PurgeDueAsync(database, files, clock.GetUtcNow(), logger, cancellationToken);
        await DeliveryQueue.PurgeAsync(database, clock.GetUtcNow(), cancellationToken);
        await AssistantJobs.PurgeAsync(database, clock.GetUtcNow(), cancellationToken);
        await AccountRules.PurgeTextAsync(database, clock.GetUtcNow(), cancellationToken);
        await ReportJobs.PurgeAsync(database, clock.GetUtcNow(), cancellationToken);
        await SignInLock.PurgeAsync(database, clock.GetUtcNow(), cancellationToken);
        await TwoFactorCodes.PurgeAsync(database, clock.GetUtcNow(), cancellationToken);
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            var sleep = Schedule.Retry;
            // Uma falha passageira (banco fora) não pode derrubar a API; a próxima rodada tenta de novo.
            try
            {
                sleep = Schedule.SleepUntil(await RunAsync(stoppingToken), clock.GetUtcNow());
            }
            catch (Exception exception) when (!stoppingToken.IsCancellationRequested)
            {
                logger.LogError(exception, "Falha nas tarefas agendadas.");
            }

            await bell.WaitAsync(sleep, stoppingToken);
        }
    }
}
