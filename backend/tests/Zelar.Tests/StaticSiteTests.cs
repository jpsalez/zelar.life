using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;

namespace Zelar.Tests;

public sealed class StaticSiteTests(SiteApi site) : IClassFixture<SiteApi>
{
    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    [Theory]
    [InlineData("/")]
    [InlineData("/hoje")]
    [InlineData("/convite/abc-123")]
    [InlineData("/relatorios/0190a1b2/fontes")]
    public async Task Rota_do_app_devolve_o_index(string path)
    {
        using var client = site.Api.CreateClient();

        var response = await client.GetAsync(path, Cancellation);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("text/html", response.Content.Headers.ContentType?.MediaType);
        Assert.Equal(SiteApi.Index, await response.Content.ReadAsStringAsync(Cancellation));
        Assert.Equal("no-cache", response.Headers.CacheControl?.ToString());
    }

    [Theory]
    [InlineData("GET", "/api/v1/nao-existe")]
    [InlineData("GET", "/api")]
    [InlineData("POST", "/api/v1/nao-existe")]
    [InlineData("GET", "/r")]
    [InlineData("GET", "/r/a/b")]
    [InlineData("GET", "/health/detalhe")]
    [InlineData("GET", "/assets/sumiu-0a1b2c3d.js")]
    [InlineData("POST", "/hoje")]
    public async Task Rota_inexistente_do_servidor_devolve_404_em_problem_json_nao_o_index(
        string method, string path)
    {
        using var client = site.Api.CreateClient();

        var response = await client.SendAsync(new(new(method), path), Cancellation);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>(Cancellation);
        Assert.Equal("not_found", problem.GetProperty("code").GetString());
    }

    [Fact]
    public async Task Link_do_relatorio_e_health_nao_caem_no_index()
    {
        using var client = site.Api.CreateClient();

        var link = await client.GetAsync("/r/chute", Cancellation);
        var health = await client.GetAsync("/health", Cancellation);

        Assert.Equal(HttpStatusCode.NotFound, link.StatusCode);
        Assert.Equal("Este link não vale mais.", await link.Content.ReadAsStringAsync(Cancellation));
        Assert.Equal(HttpStatusCode.OK, health.StatusCode);
        Assert.Empty(await health.Content.ReadAsStringAsync(Cancellation));
    }

    [Theory]
    [InlineData("/index.html", "no-cache")]
    [InlineData("/sw.js", "no-cache")]
    [InlineData("/favicon.png", "no-cache")]
    [InlineData("/assets/index-0a1b2c3d.js", "public, max-age=31536000, immutable")]
    public async Task So_arquivo_com_hash_no_nome_fica_em_cache_longo(string path, string cacheControl)
    {
        using var client = site.Api.CreateClient();

        var response = await client.GetAsync(path, Cancellation);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(cacheControl, response.Headers.CacheControl?.ToString());
    }

    [Theory]
    [InlineData("/.well-known/assetlinks.json", "application/json")]
    [InlineData("/zelar.apk", "application/vnd.android.package-archive")]
    public async Task App_android_e_a_ligacao_com_ele_saem_com_o_tipo_certo(string path, string contentType)
    {
        using var client = site.Api.CreateClient();

        var response = await client.GetAsync(path, Cancellation);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(contentType, response.Content.Headers.ContentType?.MediaType);
    }

    [Theory]
    [InlineData("/")]
    [InlineData("/hoje")]
    [InlineData("/index.html")]
    [InlineData("/sw.js")]
    public async Task Pagina_sai_com_os_cabecalhos_de_seguranca(string path)
    {
        using var client = site.Api.CreateClient();

        var response = await client.GetAsync(path, Cancellation);

        Assert.Equal("nosniff", Header(response, "X-Content-Type-Options"));
        Assert.Equal("DENY", Header(response, "X-Frame-Options"));
        Assert.Equal("strict-origin-when-cross-origin", Header(response, "Referrer-Policy"));
        var policy = Header(response, "Content-Security-Policy");
        Assert.Contains("default-src 'self'", policy);
        Assert.Contains("frame-ancestors 'none'", policy);
        Assert.DoesNotContain("unsafe", policy);
    }

    [Theory]
    [InlineData(null, "https://localhost", true)]
    [InlineData(null, "https://outro.exemplo", false)]
    [InlineData(null, "http://localhost", false)]
    [InlineData("https://app.exemplo, https://localhost", "https://app.exemplo", true)]
    [InlineData("https://app.exemplo", "https://localhost", false)]
    public async Task Cors_so_aceita_a_origem_configurada(string? configured, string origin, bool accepted)
    {
        using var api = site.Factory.CreateIsolated(builder => builder.UseSetting("Cors:Origins", configured));
        using var client = api.CreateClient();
        using var preflight = new HttpRequestMessage(HttpMethod.Options, "/api/v1/auth/sign-in");
        preflight.Headers.Add("Origin", origin);
        preflight.Headers.Add("Access-Control-Request-Method", "POST");
        preflight.Headers.Add("Access-Control-Request-Headers", "authorization,content-type");

        var response = await client.SendAsync(preflight, Cancellation);

        Assert.Equal(accepted ? origin : null, Header(response, "Access-Control-Allow-Origin"));
        Assert.Equal(accepted, response.Headers.Contains("Access-Control-Allow-Headers"));
    }

    [Fact]
    public async Task Health_responde_503_sem_banco()
    {
        using var api = site.Factory.CreateIsolated(builder => builder.UseSetting(
            "ConnectionStrings:Zelar", "Host=127.0.0.1;Port=1;Database=zelar;Username=zelar;Password=x;Timeout=2"));
        using var client = api.CreateClient();

        var response = await client.GetAsync("/health", Cancellation);

        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        Assert.DoesNotContain("127.0.0.1", await response.Content.ReadAsStringAsync(Cancellation));
    }

    private static string? Header(HttpResponseMessage response, string name) =>
        response.Headers.TryGetValues(name, out var values) ? string.Join(',', values) : null;
}

/// <summary>Uma API com um front de mentira em <c>wwwroot</c>, só para a classe.</summary>
public sealed class SiteApi : IDisposable
{
    public const string Index = "<!doctype html><title>Zelar</title>";

    private readonly string _root = Directory.CreateTempSubdirectory("zelar_test_site_").FullName;

    public SiteApi(ApiFactory factory)
    {
        Directory.CreateDirectory(Path.Combine(_root, "assets"));
        File.WriteAllText(Path.Combine(_root, "index.html"), Index);
        File.WriteAllText(Path.Combine(_root, "sw.js"), "// sw");
        File.WriteAllText(Path.Combine(_root, "favicon.png"), "png");
        File.WriteAllText(Path.Combine(_root, "assetlinks.json"), "[]");
        File.WriteAllText(Path.Combine(_root, "zelar.apk"), "apk");
        File.WriteAllText(Path.Combine(_root, "assets", "index-0a1b2c3d.js"), "// app");
        Factory = factory;
        Api = factory.CreateIsolated(builder => builder.UseWebRoot(_root));
    }

    public ApiFactory Factory { get; }

    public WebApplicationFactory<Program> Api { get; }

    public void Dispose()
    {
        Api.Dispose();
        Directory.Delete(_root, recursive: true);
    }
}
