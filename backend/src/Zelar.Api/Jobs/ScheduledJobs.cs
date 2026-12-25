using Microsoft.EntityFrameworkCore;
using Zelar.Api.Common;
using Zelar.Api.Data;
using Zelar.Api.Modules.Auth;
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
    public const long InstanceLock = 0x5A454C4152;
    private static readonly TimeSpan Interval = TimeSpan.FromSeconds(30);

    public async Task RunAsync(CancellationToken cancellationToken)
    {
        await using var scope = scopes.CreateAsyncScope();
        await RunAsync(scope.ServiceProvider.GetRequiredService<ZelarDbContext>(), cancellationToken);
    }

    /// <summary>
    /// A rodada do laço. Uma segunda instância, no ar por engano, não roda ao mesmo tempo: a trava é da sessão do
    /// banco e cai com ela. Uma depois da outra, as rodadas já não repetem efeito.
    /// </summary>
    /// <returns>Se rodou.</returns>
    public async Task<bool> RunAloneAsync(CancellationToken cancellationToken)
    {
        await using var scope = scopes.CreateAsyncScope();
        var database = scope.ServiceProvider.GetRequiredService<ZelarDbContext>();
        await database.Database.OpenConnectionAsync(cancellationToken);
        if (!await database.Database
            .SqlQuery<bool>($"""SELECT pg_try_advisory_lock({InstanceLock}) AS "Value" """)
            .SingleAsync(cancellationToken))
        {
            return false;
        }

        try
        {
            await RunAsync(database, cancellationToken);
            return true;
        }
        finally
        {
            await database.Database.ExecuteSqlAsync(
                $"SELECT pg_advisory_unlock({InstanceLock})", CancellationToken.None);
        }
    }

    private async Task RunAsync(ZelarDbContext database, CancellationToken cancellationToken)
    {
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
        await SignInLock.PurgeAsync(database, clock.GetUtcNow(), cancellationToken);
        await TwoFactorCodes.PurgeAsync(database, clock.GetUtcNow(), cancellationToken);
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(Interval, clock);
        do
        {
            // Uma falha passageira (banco fora) não pode derrubar a API; a próxima rodada tenta de novo.
            try
            {
                if (!await RunAloneAsync(stoppingToken))
                {
                    logger.LogError("Outra instância rodava as tarefas agendadas nesta hora: publique uma só.");
                }
            }
            catch (Exception exception) when (!stoppingToken.IsCancellationRequested)
            {
                logger.LogError(exception, "Falha nas tarefas agendadas.");
            }
        }
        while (await timer.WaitForNextTickAsync(stoppingToken));
    }
}
