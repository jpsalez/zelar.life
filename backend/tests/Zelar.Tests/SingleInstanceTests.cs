using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Zelar.Api.Jobs;

namespace Zelar.Tests;

public class SingleInstanceTests(ApiFactory factory)
{
    [Fact]
    public async Task Segunda_instancia_nao_roda_as_tarefas_enquanto_a_primeira_roda()
    {
        var cancellation = TestContext.Current.CancellationToken;
        using var api = factory.CreateIsolated(_ => { });
        var jobs = ActivatorUtilities.CreateInstance<ScheduledJobs>(api.Services);
        var database = api.Services.GetRequiredService<IConfiguration>().GetConnectionString("Zelar");
        // Fora do conjunto de conexões, onde a sessão (e a trava) seguiria aberta depois de fechada.
        await using (var other = new NpgsqlConnection($"{database};Pooling=false"))
        {
            await other.OpenAsync(cancellation);
            await using var hold = new NpgsqlCommand($"SELECT pg_advisory_lock({ScheduledJobs.InstanceLock})", other);
            await hold.ExecuteNonQueryAsync(cancellation);

            Assert.False(await jobs.RunAloneAsync(cancellation));
        }

        Assert.True(await jobs.RunAloneAsync(cancellation));
        Assert.True(await jobs.RunAloneAsync(cancellation));
    }
}
