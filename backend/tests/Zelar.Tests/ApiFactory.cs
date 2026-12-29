using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Pgvector.EntityFrameworkCore;
using Xunit.Sdk;
using Xunit.v3;
using Zelar.Api.Common;
using Zelar.Api.Data;
using Zelar.Api.Hosting;
using Zelar.Api.Jobs;
using Zelar.Tests;

[assembly: AssemblyFixture(typeof(ApiFactory))]
// Cada teste de PatientTests e AuthTests tem o seu banco, então todos podem rodar em paralelo.
[assembly: Parallelization(Mode = ParallelMode.All)]

namespace Zelar.Tests;

public class ApiFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    private readonly TestDatabase _shared = new($"zelar_test_{Guid.NewGuid():N}");
    private TestDatabase? _template;

    /// <summary>Onde ficam os arquivos enviados nesta execução.</summary>
    public string FilesPath { get; } = Directory.CreateTempSubdirectory("zelar_test_").FullName;

    public async ValueTask InitializeAsync()
    {
        await using var scope = Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<ZelarDbContext>().Database.MigrateAsync();
        // O modelo fica sem conexões abertas: o PostgreSQL não copia um banco em uso.
        _template = new($"{_shared.Name}_template");
        var options = new DbContextOptionsBuilder<ZelarDbContext>()
            .UseNpgsql($"{_template.ConnectionString};Pooling=false", npgsql => npgsql.UseVector()).Options;
        await using var template = new ZelarDbContext(options);
        await template.Database.MigrateAsync();
    }

    /// <summary>
    /// Uma API sobre um banco só do teste, apagado com ela. Não usa <c>WithWebHostBuilder</c> sobre a
    /// compartilhada, que guardaria cada uma até o fim da execução.
    /// </summary>
    public WebApplicationFactory<Program> CreateIsolated(Action<IWebHostBuilder> configure) =>
        new IsolatedApi(this, TestDatabase.CopyOf(_template!), configure);

    public override async ValueTask DisposeAsync()
    {
        try
        {
            await base.DisposeAsync();
        }
        finally
        {
            _shared.Dispose();
            _template?.Dispose();
            Directory.Delete(FilesPath, recursive: true);
        }
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder) => Configure(builder, _shared);

    private void Configure(IWebHostBuilder builder, TestDatabase database)
    {
        builder.UseSetting("ConnectionStrings:Zelar", database.ConnectionString);
        builder.UseSetting("Files:Path", FilesPath);
        // Também para os testes que sobem como Production.
        builder.UseSetting("Reports:LinkKey", "chave-dos-links-so-dos-testes-0123456789");
        builder.UseSetting("App:WebUrl", "http://localhost:5173");
        // Todos os testes chegam do mesmo endereço.
        builder.UseSetting("Auth:RequestsPerMinute", int.MaxValue.ToString());
        // Sem comandos do EF nem requisições no resultado dos testes.
        builder.UseSetting("Logging:LogLevel:Default", "Warning");
        // Os testes rodam os trabalhos agendados à mão, com o relógio falso, sem rodada em paralelo.
        // O envio de push e de e-mail também é chamado à mão. A conferência da configuração de produção sai
        // porque o banco dos testes tem a senha de desenvolvimento.
        builder.ConfigureTestServices(services =>
        {
            Type[] background =
                [typeof(ScheduledJobs), typeof(DeliveryDispatcher), typeof(ChangeListener), typeof(EmailDispatcher), typeof(ProductionSettingsCheck)];
            foreach (var job in services.Where(
                service => background.Contains(service.ImplementationType)).ToList())
            {
                services.Remove(job);
            }
        });
    }

    private sealed class IsolatedApi(ApiFactory shared, TestDatabase database, Action<IWebHostBuilder> configure)
        : WebApplicationFactory<Program>
    {
        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            shared.Configure(builder, database);
            configure(builder);
        }

        protected override void Dispose(bool disposing)
        {
            base.Dispose(disposing);
            database.Dispose();
        }
    }
}
