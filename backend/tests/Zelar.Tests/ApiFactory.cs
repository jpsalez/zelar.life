using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Zelar.Api.Data;
using Zelar.Api.Jobs;
using Zelar.Tests;

[assembly: AssemblyFixture(typeof(ApiFactory))]

namespace Zelar.Tests;

public class ApiFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    private readonly string _connectionString = new NpgsqlConnectionStringBuilder
    {
        Host = "127.0.0.1",
        Port = 5434,
        Username = "zelar",
        Password = "zelar_dev",
        Database = $"zelar_test_{Guid.NewGuid():N}",
    }.ConnectionString;

    /// <summary>Onde ficam os arquivos enviados nesta execução.</summary>
    public string FilesPath { get; } = Directory.CreateTempSubdirectory("zelar_test_").FullName;

    public async ValueTask InitializeAsync()
    {
        await using var scope = Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<ZelarDbContext>().Database.MigrateAsync();
    }

    public override async ValueTask DisposeAsync()
    {
        await using (var scope = Services.CreateAsyncScope())
        {
            await scope.ServiceProvider.GetRequiredService<ZelarDbContext>().Database.EnsureDeletedAsync();
        }

        await base.DisposeAsync();
        Directory.Delete(FilesPath, recursive: true);
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseSetting("ConnectionStrings:Zelar", _connectionString);
        builder.UseSetting("Files:Path", FilesPath);
        // Sem comandos do EF nem requisições no resultado dos testes.
        builder.UseSetting("Logging:LogLevel:Default", "Warning");
        // Os testes rodam os trabalhos agendados à mão, com o relógio falso, sem rodada em paralelo.
        builder.ConfigureTestServices(services => services.Remove(
            services.Single(service => service.ImplementationType == typeof(ScheduledJobs))));
    }
}
