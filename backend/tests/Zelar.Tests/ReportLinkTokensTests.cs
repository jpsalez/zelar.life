using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting.Internal;
using Zelar.Api.Modules.Reports;

namespace Zelar.Tests;

public class ReportLinkTokensTests(ApiFactory factory)
{
    private const string DevelopmentKey = "somente-para-desenvolvimento-chave-dos-links";
    private const string OwnKey = "uma-chave-propria-com-mais-de-32-caracteres";

    private static ReportLinkTokens Tokens(string environment, string? key, string? webUrl) => new(
        new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Reports:LinkKey"] = key,
                ["App:WebUrl"] = webUrl,
            })
            .Build(),
        new HostingEnvironment { EnvironmentName = environment });

    [Fact]
    public void A_api_nao_sobe_fora_de_Development_com_a_chave_do_repositorio()
    {
        using var api = factory.CreateIsolated(builder => builder
            .UseEnvironment("Production")
            .UseSetting("Reports:LinkKey", DevelopmentKey));

        var error = Assert.Throws<InvalidOperationException>(() => api.CreateClient());

        Assert.Contains("Reports:LinkKey", error.Message);
        Assert.DoesNotContain(DevelopmentKey, error.Message);
    }

    [Theory]
    [InlineData("Production", OwnKey, null)]
    [InlineData("Production", OwnKey, " ")]
    [InlineData("Production", "curta", "https://zelar.app")]
    [InlineData("Staging", DevelopmentKey, "https://zelar.app")]
    public void Fora_de_Development_chave_e_endereco_proprios_sao_obrigatorios(
        string environment, string key, string? webUrl) =>
        Assert.Throws<InvalidOperationException>(() => Tokens(environment, key, webUrl));

    [Theory]
    [InlineData("Production", OwnKey, "https://zelar.app", "https://zelar.app")]
    [InlineData("Production", OwnKey, "https://zelar.app/", "https://zelar.app")]
    [InlineData("Development", DevelopmentKey, null, "http://localhost:5173")]
    public void O_link_sai_do_endereco_do_site_sem_barra_dobrada(
        string environment, string key, string? webUrl, string expected) =>
        Assert.StartsWith($"{expected}/r/", Tokens(environment, key, webUrl).Url(Guid.NewGuid()));
}
