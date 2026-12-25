using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Console;
using Microsoft.Extensions.Options;
using Zelar.Api.Hosting;

namespace Zelar.Tests;

public class ProductionSettingsTests(ApiFactory factory)
{
    private static readonly Dictionary<string, string?> Complete = new()
    {
        ["ConnectionStrings:Zelar"] = "Host=postgres;Database=zelar;Username=zelar;Password=uma-senha-so-daqui",
        ["App:WebUrl"] = "https://zelar.exemplo",
        ["DataProtection:KeysPath"] = "/dados/chaves",
        ["Files:Path"] = "/dados/arquivos",
    };

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    [Fact]
    public void Configuracao_completa_nao_tem_o_que_corrigir() => Assert.Empty(ProblemsWith([]));

    [Theory]
    [InlineData("ConnectionStrings:Zelar", null)]
    [InlineData("ConnectionStrings:Zelar", "Host=postgres;Database=zelar;Username=zelar;Password=zelar_dev")]
    [InlineData("App:WebUrl", null)]
    [InlineData("App:WebUrl", "http://localhost:5173")]
    [InlineData("App:WebUrl", "zelar.exemplo")]
    [InlineData("DataProtection:KeysPath", " ")]
    [InlineData("Files:Path", null)]
    public void Segredo_ausente_ou_de_desenvolvimento_e_apontado_pelo_nome_sem_o_valor(string key, string? value)
    {
        var problem = Assert.Single(ProblemsWith(new() { [key] = value }));

        Assert.StartsWith(key, problem);
        Assert.DoesNotContain("zelar_dev", problem);
    }

    [Fact]
    public void Confirmacao_de_email_obrigatoria_so_vale_com_fornecedor_de_email()
    {
        Dictionary<string, string?> required = new() { ["Auth:RequireConfirmedEmail"] = "true" };

        var problem = Assert.Single(ProblemsWith(required));

        Assert.StartsWith("Auth:RequireConfirmedEmail", problem);
        Assert.Empty(ProblemsWith(required, emailSimulated: false));
        Assert.Empty(ProblemsWith(new() { ["Auth:RequireConfirmedEmail"] = "false" }));
    }

    [Fact]
    public void Fora_de_Development_a_API_nao_sobe_exigindo_confirmacao_com_o_email_simulado()
    {
        using var api = WithCheck("Production", new(Complete) { ["Auth:RequireConfirmedEmail"] = "true" });

        var failure = Assert.Throws<InvalidOperationException>(() => api.CreateClient());

        Assert.Contains("Auth:RequireConfirmedEmail", failure.Message);
    }

    [Theory]
    [InlineData("Production")]
    [InlineData("Staging")]
    public void Fora_de_Development_a_API_nao_sobe_com_a_configuracao_de_desenvolvimento(string environment)
    {
        using var api = WithCheck(environment, []);

        var failure = Assert.Throws<InvalidOperationException>(() => api.CreateClient());

        Assert.Contains("ConnectionStrings:Zelar usa a senha de desenvolvimento.", failure.Message);
        Assert.Contains("App:WebUrl", failure.Message);
        Assert.Contains("DataProtection:KeysPath", failure.Message);
    }

    [Fact]
    public void Fora_de_Development_a_API_nao_sobe_sem_a_chave_dos_links()
    {
        using var api = WithCheck("Production", new(Complete) { ["Reports:LinkKey"] = "" });

        Assert.Throws<InvalidOperationException>(() => api.CreateClient());
    }

    [Theory]
    [InlineData("Production", true)]
    [InlineData("Development", false)]
    public async Task Com_tudo_configurado_ou_em_Development_a_API_sobe(string environment, bool complete)
    {
        var keys = Directory.CreateTempSubdirectory("zelar_test_keys_");
        try
        {
            using var api = WithCheck(
                environment, complete ? new(Complete) { ["DataProtection:KeysPath"] = keys.FullName } : []);
            using var client = api.CreateClient();

            var response = await client.GetAsync("/api/v1/auth/me", Cancellation);

            Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        }
        finally
        {
            keys.Delete(recursive: true);
        }
    }

    [Fact]
    public void Chaves_guardadas_na_pasta_valem_depois_de_trocar_a_versao()
    {
        var folder = Directory.CreateTempSubdirectory("zelar_test_keys_");
        try
        {
            using var before = factory.CreateIsolated(
                builder => builder.UseSetting("DataProtection:KeysPath", folder.FullName));
            using var after = factory.CreateIsolated(
                builder => builder.UseSetting("DataProtection:KeysPath", folder.FullName));

            var secret = Protector(before.Services).Protect("sessão");

            Assert.NotEmpty(folder.GetFiles("key-*.xml"));
            Assert.Equal("sessão", Protector(after.Services).Unprotect(secret));
        }
        finally
        {
            folder.Delete(recursive: true);
        }
    }

    [Theory]
    [InlineData("Production")]
    [InlineData("Staging")]
    public void Log_publicado_nao_leva_o_escopo_do_pedido_que_traria_o_caminho(string environment)
    {
        using var api = factory.CreateIsolated(builder => builder.UseEnvironment(environment));

        var console = api.Services.GetRequiredService<IOptions<SimpleConsoleFormatterOptions>>().Value;

        // A linha única só vem do appsettings.json: prova que foi ele o lido.
        Assert.True(console.SingleLine);
        Assert.False(console.IncludeScopes);
    }

    [Fact]
    public async Task Publicado_sem_fornecedor_de_email_a_nova_senha_responde_indisponivel()
    {
        using var api = factory.CreateIsolated(builder => builder.UseEnvironment("Production"));
        using var client = api.CreateClient();

        var response = await client.PostAsJsonAsync(
            "/api/v1/auth/password-reset", new { email = "alguem@exemplo.com" }, Cancellation);

        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>(Cancellation);
        Assert.Equal("email_unavailable", problem.GetProperty("code").GetString());
    }

    private static IDataProtector Protector(IServiceProvider services) =>
        services.GetRequiredService<IDataProtectionProvider>().CreateProtector("teste");

    private static List<string> ProblemsWith(Dictionary<string, string?> changes, bool emailSimulated = true)
    {
        var settings = new Dictionary<string, string?>(Complete);
        foreach (var (key, value) in changes)
        {
            settings[key] = value;
        }

        return
        [
            .. ProductionSettingsCheck.Problems(
                new ConfigurationBuilder().AddInMemoryCollection(settings).Build(), emailSimulated),
        ];
    }

    /// <summary>A conferência que a fábrica dos testes tira, de volta.</summary>
    private Microsoft.AspNetCore.Mvc.Testing.WebApplicationFactory<Program> WithCheck(
        string environment, Dictionary<string, string?> settings) =>
        factory.CreateIsolated(builder =>
        {
            builder.UseEnvironment(environment);
            foreach (var (key, value) in settings)
            {
                builder.UseSetting(key, value);
            }

            builder.ConfigureTestServices(services => services.AddHostedService<ProductionSettingsCheck>());
        });
}
