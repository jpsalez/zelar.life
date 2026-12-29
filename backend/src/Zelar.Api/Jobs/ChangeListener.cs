using Npgsql;
using Zelar.Api.Common;

namespace Zelar.Api.Jobs;

/// <summary>
/// Ouve o que os gatilhos do banco anunciam a cada commit, de qualquer instância, e acorda quem trabalha com isso.
/// </summary>
public class ChangeListener(
    IConfiguration configuration, ChangeFeed feed, ScheduleBell schedule, PushBell push,
    EmailBell email, ILogger<ChangeListener> logger)
    : BackgroundService
{
    private static readonly TimeSpan Retry = TimeSpan.FromSeconds(5);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await ListenAsync(stoppingToken);
            }
            catch (Exception exception) when (!stoppingToken.IsCancellationRequested)
            {
                feed.SetListening(false);
                logger.LogError("Falha ao ouvir as mudanças do banco: {Error}", exception.GetType().Name);
                await Task.Delay(Retry, stoppingToken);
            }
        }
    }

    private async Task ListenAsync(CancellationToken cancellationToken)
    {
        // Uma conexão só dela, conferida: caída em silêncio, ela pararia de ouvir sem erro.
        await using var connection = new NpgsqlConnection(
            new NpgsqlConnectionStringBuilder(configuration.GetConnectionString("Zelar"))
            {
                Pooling = false,
                KeepAlive = 30,
            }.ConnectionString);
        connection.Notification += (_, notification) => Announce(notification.Payload);
        await connection.OpenAsync(cancellationToken);
        await using (var listen = new NpgsqlCommand("LISTEN zelar_changes", connection))
        {
            await listen.ExecuteNonQueryAsync(cancellationToken);
        }

        // O que mudou enquanto não se ouvia.
        feed.SetListening(true);
        schedule.Ring();
        push.Ring();
        email.Ring();
        while (true)
        {
            await connection.WaitAsync(cancellationToken);
        }
    }

    private void Announce(string payload)
    {
        var parts = payload.Split(':');
        if (parts[0] == ChangeTopics.Delivery)
        {
            push.Ring();
            email.Ring();
            return;
        }

        if (parts[0] is ChangeTopics.Care or ChangeTopics.Emergency)
        {
            schedule.Ring();
        }

        feed.Publish(new(
            parts[0], Guid.Parse(parts[1]), parts.Length > 2 ? Guid.Parse(parts[2]) : null));
    }
}
