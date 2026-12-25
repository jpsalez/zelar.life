using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Zelar.Api.Common;
using Zelar.Api.Data;
using Zelar.Api.Modules.Auth;

namespace Zelar.Tests;

public sealed class AuthTests : IDisposable
{
    private const string Password = "senha-boa-1";
    private readonly FakeClock _clock = new(new DateTimeOffset(2030, 1, 2, 3, 0, 0, TimeSpan.Zero));
    private readonly Outbox _outbox = new();
    private readonly WebApplicationFactory<Program> _api;
    private readonly HttpClient _client;
    private readonly string _email = $"{Guid.NewGuid():N}@exemplo.com";

    public AuthTests(ApiFactory factory)
    {
        _api = factory.CreateIsolated(builder => builder
            // A disputa pelo mesmo e-mail faz o EF registrar o erro que a API já trata.
            .UseSetting("Logging:LogLevel:Microsoft.EntityFrameworkCore", "Critical")
            .ConfigureTestServices(services =>
            {
                services.AddSingleton<TimeProvider>(_clock);
                services.AddSingleton<IEmailSender>(_outbox);
            }));
        _client = _api.CreateClient();
    }

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    public void Dispose()
    {
        _client.Dispose();
        _api.Dispose();
    }

    [Fact]
    public async Task Sign_up_sign_in_me_refresh_and_sign_out_work_end_to_end()
    {
        var created = await SignUpAsync();
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);

        var session = await ReadSessionAsync(await SignInAsync(Password));
        Assert.Equal("11912345678", session.User.Phone);
        Assert.False(session.User.EmailConfirmed);
        var me = await GetMeAsync(session.AccessToken);
        Assert.Equal(_email, (await me.Content.ReadFromJsonAsync<UserResponse>(Cancellation))!.Email);

        var renewed = await ReadSessionAsync(await RefreshAsync(session.RefreshToken));
        Assert.NotEqual(session.RefreshToken, renewed.RefreshToken);
        Assert.Equal(HttpStatusCode.NoContent, (await SignOutAsync(renewed)).StatusCode);

        await AssertErrorAsync(await RefreshAsync(renewed.RefreshToken), HttpStatusCode.Unauthorized, "unauthenticated");
    }

    [Fact]
    public async Task Password_and_tokens_are_stored_only_as_hashes()
    {
        var session = await ReadSessionAsync(await SignUpAsync());
        await PostAsync("password-reset", new { email = _email });
        await SendEmailsAsync();

        await using var scope = _api.Services.CreateAsyncScope();
        var database = scope.ServiceProvider.GetRequiredService<ZelarDbContext>();
        var user = await database.Users.SingleAsync(user => user.Email == _email, Cancellation);
        var token = await database.RefreshTokens.SingleAsync(token => token.UserId == user.Id, Cancellation);
        var reset = await database.PasswordResets.SingleAsync(reset => reset.UserId == user.Id, Cancellation);
        Assert.DoesNotContain(Password, user.PasswordHash);
        Assert.NotEqual(session.RefreshToken, token.TokenHash);
        Assert.NotEqual(await LastTokenAsync(), reset.TokenHash);
    }

    [Fact]
    public async Task C1_1_Email_repeated_in_another_case_is_refused()
    {
        await SignUpAsync();

        var repeated = await SignUpAsync(email: $" {_email.ToUpperInvariant()} ");

        await AssertErrorAsync(repeated, HttpStatusCode.Conflict, "email_taken");
    }

    [Fact]
    public async Task Simultaneous_sign_ups_create_one_account()
    {
        var responses = await Task.WhenAll(Enumerable.Range(0, 4).Select(_ => SignUpAsync()));

        Assert.Single(responses, response => response.StatusCode == HttpStatusCode.Created);
        Assert.Equal(3, responses.Count(response => response.StatusCode == HttpStatusCode.Conflict));
    }

    [Theory]
    [InlineData("password", "1234567")]
    [InlineData("phone", "912345678")]
    [InlineData("acceptedTerms", false)]
    [InlineData("email", "sem-arroba")]
    [InlineData("name", "   ")]
    public async Task Invalid_sign_up_field_is_named_in_the_error(string field, object value)
    {
        var body = SignUpBody(_email);
        body[field] = value;

        var response = await PostAsync("sign-up", body);

        var problem = await AssertErrorAsync(response, HttpStatusCode.BadRequest, "validation");
        Assert.True(problem.GetProperty("errors").TryGetProperty(field, out _), problem.ToString());
    }

    [Theory]
    [InlineData("sign-up", """{}""")]
    [InlineData("sign-in", """{"email": null, "password": null}""")]
    [InlineData("refresh", """{}""")]
    public async Task Missing_or_null_field_is_a_validation_error(string route, string json)
    {
        var response = await _client.PostAsync(
            $"/api/v1/auth/{route}", new StringContent(json, null, "application/json"), Cancellation);

        await AssertErrorAsync(response, HttpStatusCode.BadRequest, "validation");
    }

    [Fact]
    public async Task Fifth_wrong_password_locks_the_account_for_15_minutes()
    {
        await SignUpAsync();
        for (var attempt = 0; attempt < 4; attempt++)
        {
            await AssertErrorAsync(await SignInAsync("errada"), HttpStatusCode.Unauthorized, "unauthenticated");
        }

        await AssertErrorAsync(await SignInAsync("errada"), HttpStatusCode.TooManyRequests, "too_many_attempts");
        _clock.Now += TimeSpan.FromMinutes(14);
        await AssertErrorAsync(await SignInAsync(Password), HttpStatusCode.TooManyRequests, "too_many_attempts");
        _clock.Now += TimeSpan.FromMinutes(1);

        Assert.Equal(HttpStatusCode.OK, (await SignInAsync(Password)).StatusCode);
    }

    [Fact]
    public async Task Successful_sign_in_resets_the_failed_attempts()
    {
        await SignUpAsync();
        for (var attempt = 0; attempt < 4; attempt++)
        {
            await SignInAsync("errada");
        }

        await SignInAsync(Password);

        Assert.Equal(HttpStatusCode.Unauthorized, (await SignInAsync("errada")).StatusCode);
    }

    [Fact]
    public async Task Simultaneous_guesses_do_not_get_past_the_limit()
    {
        await SignUpAsync();

        var responses = await Task.WhenAll(Enumerable.Range(0, 12).Select(_ => SignInAsync("errada")));

        Assert.Equal(4, responses.Count(response => response.StatusCode == HttpStatusCode.Unauthorized));
        Assert.Equal(8, responses.Count(response => response.StatusCode == HttpStatusCode.TooManyRequests));
    }

    [Fact]
    public async Task Unknown_email_and_wrong_password_get_the_same_answer()
    {
        await SignUpAsync();

        var wrong = await ReadDetailAsync(await SignInAsync("errada"));
        var unknown = await ReadDetailAsync(await SignInAsync(Password, "ninguem@exemplo.com"));

        Assert.Equal(wrong, unknown);
    }

    [Fact]
    public async Task Reusing_a_rotated_token_revokes_the_whole_chain()
    {
        var first = await ReadSessionAsync(await SignUpAsync());
        var second = await ReadSessionAsync(await RefreshAsync(first.RefreshToken));
        var third = await ReadSessionAsync(await RefreshAsync(second.RefreshToken));
        var otherDevice = await ReadSessionAsync(await SignInAsync(Password));

        Assert.Equal(HttpStatusCode.Unauthorized, (await RefreshAsync(first.RefreshToken)).StatusCode);

        Assert.Equal(HttpStatusCode.Unauthorized, (await RefreshAsync(third.RefreshToken)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await RefreshAsync(otherDevice.RefreshToken)).StatusCode);
    }

    [Fact]
    public async Task Simultaneous_refreshes_of_one_token_leave_no_live_token()
    {
        var session = await ReadSessionAsync(await SignUpAsync());

        var responses = await Task.WhenAll(
            RefreshAsync(session.RefreshToken), RefreshAsync(session.RefreshToken));

        var winner = Assert.Single(responses, response => response.StatusCode == HttpStatusCode.OK);
        var renewed = await ReadSessionAsync(winner);
        Assert.Equal(HttpStatusCode.Unauthorized, (await RefreshAsync(renewed.RefreshToken)).StatusCode);
    }

    [Fact]
    public async Task Access_token_lasts_15_minutes_and_session_30_days()
    {
        var session = await ReadSessionAsync(await SignUpAsync());
        _clock.Now += TimeSpan.FromMinutes(15);
        await AssertErrorAsync(await GetMeAsync(session.AccessToken), HttpStatusCode.Unauthorized, "unauthenticated");

        _clock.Now += TimeSpan.FromDays(29);
        var renewed = await ReadSessionAsync(await RefreshAsync(session.RefreshToken));
        _clock.Now += TimeSpan.FromDays(1);

        Assert.Equal(HttpStatusCode.Unauthorized, (await RefreshAsync(renewed.RefreshToken)).StatusCode);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("qualquer-coisa")]
    public async Task Me_and_sign_out_require_a_valid_access_token(string? token)
    {
        await AssertErrorAsync(await GetMeAsync(token), HttpStatusCode.Unauthorized, "unauthenticated");
        var signOut = await PostAsync("sign-out", new { refreshToken = "x" });
        await AssertErrorAsync(signOut, HttpStatusCode.Unauthorized, "unauthenticated");
    }

    [Fact]
    public async Task Sign_out_does_not_revoke_another_account_session()
    {
        var mine = await ReadSessionAsync(await SignUpAsync());
        var other = await ReadSessionAsync(await SignUpAsync(email: $"outra-{_email}"));

        await SignOutAsync(mine with { RefreshToken = other.RefreshToken });

        Assert.Equal(HttpStatusCode.OK, (await RefreshAsync(other.RefreshToken)).StatusCode);
    }

    [Fact]
    public async Task Password_reset_answers_the_same_for_an_unknown_email()
    {
        await SignUpAsync();

        var known = await PostAsync("password-reset", new { email = _email });
        var unknown = await PostAsync("password-reset", new { email = $"nao-{_email}" });

        Assert.Equal(HttpStatusCode.Accepted, known.StatusCode);
        Assert.Equal(known.StatusCode, unknown.StatusCode);
        Assert.Equal(
            await known.Content.ReadAsStringAsync(Cancellation), await unknown.Content.ReadAsStringAsync(Cancellation));
        await SendEmailsAsync();
        Assert.DoesNotContain(_outbox.Messages, message => message.To == $"nao-{_email}");
    }

    [Fact]
    public async Task Password_reset_works_once_and_ends_every_session_and_lock()
    {
        var session = await ReadSessionAsync(await SignUpAsync());
        using var register = new HttpRequestMessage(HttpMethod.Put, "/api/v1/devices")
        {
            Content = JsonContent.Create(new { pushToken = "celular", platform = "android", appVersion = "1.0" }),
            Headers = { Authorization = new("Bearer", session.AccessToken) },
        };
        (await _client.SendAsync(register, Cancellation)).EnsureSuccessStatusCode();
        for (var attempt = 0; attempt < 5; attempt++)
        {
            await SignInAsync("errada");
        }

        await PostAsync("password-reset", new { email = _email });
        var older = await LastTokenAsync();
        _clock.Now += TimeSpan.FromMinutes(1);
        await PostAsync("password-reset", new { email = _email });
        var token = await LastTokenAsync();

        var confirmed = await ResetAsync(token, "senha-nova-2");

        Assert.Equal(HttpStatusCode.NoContent, confirmed.StatusCode);
        await AssertErrorAsync(await ResetAsync(token, "senha-nova-3"), HttpStatusCode.BadRequest, "reset_invalid");
        await AssertErrorAsync(await ResetAsync(older, "senha-nova-3"), HttpStatusCode.BadRequest, "reset_invalid");
        Assert.Equal(HttpStatusCode.Unauthorized, (await RefreshAsync(session.RefreshToken)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await SignInAsync(Password)).StatusCode);
        var renewed = await ReadSessionAsync(await SignInAsync("senha-nova-2"));
        Assert.True(renewed.User.EmailConfirmed);
        await using var scope = _api.Services.CreateAsyncScope();
        Assert.False(await scope.ServiceProvider.GetRequiredService<ZelarDbContext>().Devices.AnyAsync(Cancellation));
    }

    [Fact]
    public async Task Pedidos_seguidos_de_nova_senha_para_a_mesma_conta_geram_um_link_por_minuto()
    {
        await SignUpAsync();
        await SendEmailsAsync();
        var confirmation = _outbox.Messages.Count;

        var responses = new List<HttpResponseMessage>();
        for (var request = 0; request < 5; request++)
        {
            responses.Add(await PostAsync("password-reset", new { email = _email }));
        }

        await SendEmailsAsync();
        Assert.All(responses, response => Assert.Equal(HttpStatusCode.Accepted, response.StatusCode));
        Assert.Equal(confirmation + 1, _outbox.Messages.Count);
        _clock.Now += TimeSpan.FromMinutes(1);
        await PostAsync("password-reset", new { email = _email });
        await SendEmailsAsync();
        Assert.Equal(confirmation + 2, _outbox.Messages.Count);
    }

    [Fact]
    public async Task Password_reset_link_expires_after_one_hour()
    {
        await SignUpAsync();
        await PostAsync("password-reset", new { email = _email });
        var token = await LastTokenAsync();
        _clock.Now += TimeSpan.FromHours(1);

        var response = await ResetAsync(token, "senha-nova-2");

        await AssertErrorAsync(response, HttpStatusCode.BadRequest, "reset_invalid");
    }

    [Fact]
    public async Task Confirmation_link_confirms_the_email_and_a_forged_one_does_not()
    {
        var session = await ReadSessionAsync(await SignUpAsync());

        var forged = await PostAsync("confirm-email", new { token = "forjado" });
        await AssertErrorAsync(forged, HttpStatusCode.BadRequest, "token_invalid");
        var confirmed = await PostAsync("confirm-email", new { token = await LastTokenAsync() });

        Assert.Equal(HttpStatusCode.NoContent, confirmed.StatusCode);
        var me = await GetMeAsync(session.AccessToken);
        Assert.True((await me.Content.ReadFromJsonAsync<UserResponse>(Cancellation))!.EmailConfirmed);
    }

    [Theory]
    [InlineData("Production", false)]
    [InlineData("Development", true)]
    public async Task Fake_email_sender_logs_the_secret_only_in_development(string environment, bool logged)
    {
        var log = new Log();

        await new FakeEmailSender(log, new Environment(environment))
            .SendAsync("a@exemplo.com", "Assunto", "link-secreto", Cancellation);

        Assert.Equal(logged, Assert.Single(log.Lines).Contains("link-secreto"));
    }

    private Dictionary<string, object> SignUpBody(string email) => new()
    {
        ["name"] = "Carla Souza",
        ["email"] = email,
        ["phone"] = "(11) 91234-5678",
        ["password"] = Password,
        ["acceptedTerms"] = true,
    };

    private Task<HttpResponseMessage> PostAsync(string route, object body) =>
        _client.PostAsJsonAsync($"/api/v1/auth/{route}", body, Cancellation);

    private Task<HttpResponseMessage> SignUpAsync(string? email = null) =>
        PostAsync("sign-up", SignUpBody(email ?? _email));

    private Task<HttpResponseMessage> SignInAsync(string password, string? email = null) =>
        PostAsync("sign-in", new { email = email ?? _email, password });

    private Task<HttpResponseMessage> RefreshAsync(string refreshToken) => PostAsync("refresh", new { refreshToken });

    private Task<HttpResponseMessage> ResetAsync(string token, string password) =>
        PostAsync("password-reset/confirm", new { token, password });

    private Task<HttpResponseMessage> GetMeAsync(string? accessToken) =>
        SendAsync(HttpMethod.Get, "me", accessToken, null);

    private Task<HttpResponseMessage> SignOutAsync(Session session) =>
        SendAsync(
            HttpMethod.Post, "sign-out", session.AccessToken,
            JsonContent.Create(new { refreshToken = session.RefreshToken }));

    private Task<HttpResponseMessage> SendAsync(
        HttpMethod method, string route, string? accessToken, HttpContent? content)
    {
        var request = new HttpRequestMessage(method, $"/api/v1/auth/{route}") { Content = content };
        if (accessToken is not null)
        {
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
        }

        return _client.SendAsync(request, Cancellation);
    }

    private static async Task<Session> ReadSessionAsync(HttpResponseMessage response)
    {
        Assert.True(response.IsSuccessStatusCode, response.StatusCode.ToString());
        return (await response.Content.ReadFromJsonAsync<Session>(Cancellation))!;
    }

    private static async Task<string?> ReadDetailAsync(HttpResponseMessage response) =>
        (await AssertErrorAsync(response, HttpStatusCode.Unauthorized, "unauthenticated"))
            .GetProperty("detail").GetString();

    private static async Task<JsonElement> AssertErrorAsync(
        HttpResponseMessage response, HttpStatusCode status, string code)
    {
        Assert.Equal(status, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>(Cancellation);
        Assert.Equal(code, problem.GetProperty("code").GetString());
        return problem;
    }

    private Task SendEmailsAsync() =>
        _api.Services.GetRequiredService<EmailQueue>().SendPendingAsync(Cancellation);

    private async Task<string> LastTokenAsync()
    {
        await SendEmailsAsync();
        return _outbox.LastToken(_email);
    }

    private class Outbox : IEmailSender
    {
        public List<(string To, string Body)> Messages { get; } = [];

        public string LastToken(string to) => Messages.Last(message => message.To == to).Body.Split("#token=")[1];

        public Task SendAsync(string to, string subject, string body, CancellationToken cancellationToken)
        {
            lock (Messages)
            {
                Messages.Add((to, body));
            }

            return Task.CompletedTask;
        }
    }

    private class Log : ILogger<FakeEmailSender>
    {
        public List<string> Lines { get; } = [];

        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        void ILogger.Log<TState>(
            LogLevel logLevel, EventId eventId, TState state, Exception? exception,
            Func<TState, Exception?, string> formatter) => Lines.Add(formatter(state, exception));
    }

    private class Environment(string name) : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = name;
        public string ApplicationName { get; set; } = "Zelar";
        public string ContentRootPath { get; set; } = "";
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }
}
