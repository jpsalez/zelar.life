using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Net.Http.Headers;

namespace Zelar.Tests;

/// <summary>A sessão do site: o token de renovação só no cookie, e o cookie só para a página do próprio site.</summary>
public sealed class SessionCookieTests : IDisposable
{
    private const string Site = "http://localhost";
    private const string CookieName = "zelar_refresh";
    private readonly FakeClock _clock = new(new DateTimeOffset(2030, 1, 2, 3, 0, 0, TimeSpan.Zero));
    private readonly ApiFactory _factory;
    private readonly WebApplicationFactory<Program> _api;
    private readonly HttpClient _client;

    public SessionCookieTests(ApiFactory factory)
    {
        _factory = factory;
        _api = CreateApi("Production");
        _client = CreateClient(_api);
    }

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    public void Dispose()
    {
        _client.Dispose();
        _api.Dispose();
    }

    [Fact]
    public async Task Sign_up_and_sign_in_put_the_refresh_token_only_in_a_locked_down_cookie()
    {
        foreach (var response in new[] { await SignUpAsync(_client), await SignInAsync() })
        {
            var cookie = ReadCookie(response);

            Assert.True(response.IsSuccessStatusCode);
            Assert.True(cookie.HttpOnly);
            Assert.True(cookie.Secure);
            Assert.Equal(Microsoft.Net.Http.Headers.SameSiteMode.Strict, cookie.SameSite);
            Assert.Equal("/api/v1/auth", cookie.Path.Value);
            Assert.Equal(_clock.Now.AddDays(30), cookie.Expires);
            Assert.False(cookie.Domain.HasValue);
            Assert.True(response.Headers.CacheControl?.NoStore);
            await AssertNoRefreshTokenInBodyAsync(response, cookie);
        }
    }

    [Fact]
    public async Task Cookie_is_not_secure_only_in_development()
    {
        using var api = CreateApi("Development");
        using var client = CreateClient(api);

        Assert.False(ReadCookie(await SignUpAsync(client)).Secure);
    }

    [Fact]
    public async Task Refresh_by_cookie_rotates_it_and_keeps_the_token_out_of_the_body()
    {
        var first = ReadCookie(await SignUpAsync(_client)).Value.Value!;

        var renewed = await SendAsync("refresh", first, Site);

        var second = ReadCookie(renewed);
        Assert.Equal(HttpStatusCode.OK, renewed.StatusCode);
        Assert.NotEqual(first, second.Value.Value);
        Assert.True(renewed.Headers.CacheControl?.NoStore);
        Assert.Equal(_clock.Now.AddDays(30), second.Expires);
        await AssertNoRefreshTokenInBodyAsync(renewed, second);
        var session = await renewed.Content.ReadFromJsonAsync<JsonElement>(Cancellation);
        Assert.Equal(HttpStatusCode.OK, (await GetMeAsync(session.GetProperty("accessToken").GetString())).StatusCode);
        // O token já trocado, apresentado de novo, derruba também o novo.
        Assert.Equal(HttpStatusCode.Unauthorized, (await SendAsync("refresh", first, Site)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await SendAsync("refresh", second.Value.Value, Site)).StatusCode);
    }

    [Theory]
    [InlineData("refresh", "https://outro.exemplo", null)]
    [InlineData("refresh", "http://localhost:8080", null)]
    [InlineData("refresh", "null", null)]
    [InlineData("refresh", null, null)]
    [InlineData("refresh", Site, "same-site")]
    [InlineData("refresh", Site, "cross-site")]
    [InlineData("refresh", Site, "same-origin,cross-site")]
    [InlineData("sign-out", "https://outro.exemplo", null)]
    [InlineData("sign-out", null, null)]
    [InlineData("sign-out", Site, "cross-site")]
    public async Task Cookie_is_refused_when_the_request_does_not_come_from_the_site(
        string route, string? origin, string? fetchSite)
    {
        var cookie = ReadCookie(await SignUpAsync(_client)).Value.Value;

        var refused = await SendAsync(route, cookie, origin, fetchSite);

        Assert.Equal(HttpStatusCode.Forbidden, refused.StatusCode);
        Assert.False(refused.Headers.Contains(HeaderNames.SetCookie));
        Assert.Equal(HttpStatusCode.OK, (await SendAsync("refresh", cookie, Site)).StatusCode);
    }

    [Fact]
    public async Task Browser_that_says_same_origin_is_trusted_even_behind_a_proxy_that_changes_the_host()
    {
        var cookie = ReadCookie(await SignUpAsync(_client)).Value.Value;

        var renewed = await SendAsync("refresh", cookie, "https://zelar.exemplo", "same-origin");

        Assert.Equal(HttpStatusCode.OK, renewed.StatusCode);
    }

    [Fact]
    public async Task Sign_out_by_cookie_needs_no_access_token_revokes_the_session_and_deletes_the_cookie()
    {
        var cookie = ReadCookie(await SignUpAsync(_client)).Value.Value;

        var signedOut = await SendAsync("sign-out", cookie, Site);

        var deleted = ReadCookie(signedOut);
        Assert.Equal(HttpStatusCode.NoContent, signedOut.StatusCode);
        Assert.Equal("", deleted.Value.Value);
        Assert.Equal("/api/v1/auth", deleted.Path.Value);
        Assert.True(deleted.Expires < _clock.Now);
        Assert.Equal(HttpStatusCode.Unauthorized, (await SendAsync("refresh", cookie, Site)).StatusCode);
    }

    [Fact]
    public async Task Without_cookie_or_body_refresh_is_refused_and_sign_out_does_nothing()
    {
        await AssertUnauthenticatedAsync(await SendAsync("refresh", null, Site));
        await AssertUnauthenticatedAsync(await SendAsync("refresh", "inventado", Site));
        Assert.Equal(HttpStatusCode.NoContent, (await SendAsync("sign-out", null, Site)).StatusCode);
    }

    [Fact]
    public async Task App_asks_for_the_token_in_the_body_and_never_gets_the_cookie()
    {
        using var app = CreateClient(_api);
        app.DefaultRequestHeaders.Add("X-Refresh-Token", "body");
        app.DefaultRequestHeaders.Add("Origin", "https://localhost");

        var signedUp = await SignUpAsync(app);
        var first = (await signedUp.Content.ReadFromJsonAsync<JsonElement>(Cancellation))
            .GetProperty("refreshToken").GetString();
        // Sem o cabeçalho: na renovação, o corpo já diz por onde o token anda.
        var renewed = await PostAsync(_client, "refresh", new { refreshToken = first });
        var second = (await renewed.Content.ReadFromJsonAsync<JsonElement>(Cancellation))
            .GetProperty("refreshToken").GetString();
        var signedOut = await PostAsync(_client, "sign-out", new { refreshToken = second });

        Assert.NotEqual(first, second);
        Assert.True(signedUp.Headers.CacheControl?.NoStore);
        Assert.True(renewed.Headers.CacheControl?.NoStore);
        Assert.Equal(HttpStatusCode.NoContent, signedOut.StatusCode);
        Assert.All(
            new[] { signedUp, renewed, signedOut },
            response => Assert.False(response.Headers.Contains(HeaderNames.SetCookie)));
        await AssertUnauthenticatedAsync(await PostAsync(_client, "refresh", new { refreshToken = second }));
    }

    [Fact]
    public async Task Token_from_the_cookie_is_never_handed_to_the_body_even_when_the_site_asks()
    {
        var cookie = ReadCookie(await SignUpAsync(_client)).Value.Value;
        using var request = NewRequest("refresh", cookie, Site);
        request.Headers.Add("X-Refresh-Token", "body");

        var renewed = await _client.SendAsync(request, Cancellation);

        await AssertNoRefreshTokenInBodyAsync(renewed, ReadCookie(renewed));
    }

    private WebApplicationFactory<Program> CreateApi(string environment) =>
        _factory.CreateIsolated(builder => builder
            .UseEnvironment(environment)
            .ConfigureTestServices(services => services.AddSingleton<TimeProvider>(_clock)));

    // O cookie vai e volta à mão, para o teste ver o que o servidor mandou.
    private static HttpClient CreateClient(WebApplicationFactory<Program> api) =>
        api.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });

    private static Task<HttpResponseMessage> PostAsync(HttpClient client, string route, object body) =>
        client.PostAsJsonAsync($"/api/v1/auth/{route}", body, Cancellation);

    private static Task<HttpResponseMessage> SignUpAsync(HttpClient client) =>
        PostAsync(client, "sign-up", new
        {
            name = "Carla Souza",
            email = "carla@exemplo.com",
            phone = "11912345678",
            password = "senha-boa-1",
            acceptedTerms = true,
        });

    private Task<HttpResponseMessage> SignInAsync() =>
        PostAsync(_client, "sign-in", new { email = "carla@exemplo.com", password = "senha-boa-1" });

    private async Task<HttpResponseMessage> SendAsync(
        string route, string? cookie, string? origin, string? fetchSite = null)
    {
        using var request = NewRequest(route, cookie, origin);
        if (fetchSite is not null)
        {
            request.Headers.Add("Sec-Fetch-Site", fetchSite.Split(','));
        }

        return await _client.SendAsync(request, Cancellation);
    }

    private static HttpRequestMessage NewRequest(string route, string? cookie, string? origin)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, $"/api/v1/auth/{route}");
        if (cookie is not null)
        {
            request.Headers.Add("Cookie", $"{CookieName}={cookie}");
        }

        if (origin is not null)
        {
            request.Headers.Add("Origin", origin);
        }

        return request;
    }

    private async Task<HttpResponseMessage> GetMeAsync(string? accessToken)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/v1/auth/me");
        request.Headers.Authorization = new("Bearer", accessToken);
        return await _client.SendAsync(request, Cancellation);
    }

    private static SetCookieHeaderValue ReadCookie(HttpResponseMessage response)
    {
        var cookie = SetCookieHeaderValue.Parse(Assert.Single(response.Headers.GetValues(HeaderNames.SetCookie)));
        Assert.Equal(CookieName, cookie.Name.Value);
        return cookie;
    }

    private static async Task AssertNoRefreshTokenInBodyAsync(HttpResponseMessage response, SetCookieHeaderValue cookie)
    {
        var body = await response.Content.ReadAsStringAsync(Cancellation);
        Assert.DoesNotContain("refreshToken", body);
        Assert.DoesNotContain(cookie.Value.Value!, body);
    }

    private static async Task AssertUnauthenticatedAsync(HttpResponseMessage response)
    {
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>(Cancellation);
        Assert.Equal("unauthenticated", problem.GetProperty("code").GetString());
    }
}
