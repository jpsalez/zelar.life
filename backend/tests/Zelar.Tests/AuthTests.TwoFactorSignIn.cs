using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Net.Http.Headers;
using Zelar.Api.Modules.Auth;

namespace Zelar.Tests;

public sealed partial class AuthTests
{
    [Fact]
    public async Task With_two_factor_the_password_alone_opens_no_session_in_the_app_mode()
    {
        var (secret, _, _) = await EnableTwoFactorAsync(await ReadSessionAsync(await SignUpAsync()));

        var first = await SignInAsync(Password);

        Assert.Equal(HttpStatusCode.Accepted, first.StatusCode);
        Assert.True(first.Headers.CacheControl?.NoStore);
        Assert.False(first.Headers.Contains(HeaderNames.SetCookie));
        var body = await first.Content.ReadFromJsonAsync<JsonElement>(Cancellation);
        Assert.Equal(["challenge"], body.EnumerateObject().Select(property => property.Name));
        var challenge = body.GetProperty("challenge").GetString()!;
        // O pedido não serve de token de acesso nem de renovação.
        Assert.Equal(HttpStatusCode.Unauthorized, (await GetMeAsync(challenge)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await RefreshAsync(challenge)).StatusCode);

        var second = await SecondStepAsync(challenge, CodeAt(secret, 1));

        var session = await ReadSessionAsync(second);
        Assert.True(second.Headers.CacheControl?.NoStore);
        Assert.False(second.Headers.Contains(HeaderNames.SetCookie));
        Assert.Equal(HttpStatusCode.OK, (await GetMeAsync(session.AccessToken)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await RefreshAsync(session.RefreshToken)).StatusCode);
    }

    [Fact]
    public async Task On_the_site_the_cookie_only_comes_with_the_second_step()
    {
        var (secret, _, _) = await EnableTwoFactorAsync(await ReadSessionAsync(await SignUpAsync()));
        using var site = _api.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });

        var first = await site.PostAsJsonAsync(
            "/api/v1/auth/sign-in", new { email = _email, password = Password }, Cancellation);
        var challenge = (await first.Content.ReadFromJsonAsync<TwoFactorChallenge>(Cancellation))!.Challenge;
        var second = await site.PostAsJsonAsync(
            "/api/v1/auth/sign-in/two-factor", new { challenge, code = CodeAt(secret, 1) }, Cancellation);

        Assert.Equal(HttpStatusCode.Accepted, first.StatusCode);
        Assert.False(first.Headers.Contains(HeaderNames.SetCookie));
        Assert.Equal(HttpStatusCode.OK, second.StatusCode);
        var cookie = SetCookieHeaderValue.Parse(Assert.Single(second.Headers.GetValues(HeaderNames.SetCookie)));
        Assert.Equal("zelar_refresh", cookie.Name.Value);
        Assert.True(cookie.HttpOnly);
        Assert.DoesNotContain("refreshToken", await second.Content.ReadAsStringAsync(Cancellation));
    }

    [Fact]
    public async Task Challenge_works_once_lasts_5_minutes_and_only_the_latest_counts()
    {
        var (secret, _, _) = await EnableTwoFactorAsync(await ReadSessionAsync(await SignUpAsync()));

        var replaced = await ChallengeAsync();
        var used = await ChallengeAsync();
        await AssertErrorAsync(
            await SecondStepAsync(replaced, CodeAt(secret, 1)), HttpStatusCode.Unauthorized, "two_factor_expired");
        Assert.Equal(HttpStatusCode.OK, (await SecondStepAsync(used, CodeAt(secret))).StatusCode);
        await AssertErrorAsync(
            await SecondStepAsync(used, CodeAt(secret, 1)), HttpStatusCode.Unauthorized, "two_factor_expired");
        await AssertErrorAsync(
            await SecondStepAsync("inventado", CodeAt(secret)), HttpStatusCode.Unauthorized, "two_factor_expired");

        var late = await ChallengeAsync();
        _clock.Now += TimeSpan.FromMinutes(5);
        await AssertErrorAsync(
            await SecondStepAsync(late, CodeAt(secret)), HttpStatusCode.Unauthorized, "two_factor_expired");
        var onTime = await ChallengeAsync();
        _clock.Now += TimeSpan.FromMinutes(5) - TimeSpan.FromSeconds(1);
        Assert.Equal(HttpStatusCode.OK, (await SecondStepAsync(onTime, CodeAt(secret))).StatusCode);
    }

    [Fact]
    public async Task The_same_code_is_not_accepted_twice()
    {
        var (secret, _, _) = await EnableTwoFactorAsync(await ReadSessionAsync(await SignUpAsync()));
        // O código que confirmou a ativação também já foi usado.
        await AssertErrorAsync(
            await SecondStepAsync(await ChallengeAsync(), CodeAt(secret)),
            HttpStatusCode.BadRequest, "two_factor_invalid");
        var code = CodeAt(secret, 1);
        Assert.Equal(HttpStatusCode.OK, (await SecondStepAsync(await ChallengeAsync(), code)).StatusCode);

        await AssertErrorAsync(
            await SecondStepAsync(await ChallengeAsync(), code), HttpStatusCode.BadRequest, "two_factor_invalid");

        Assert.Equal(HttpStatusCode.OK, (await SecondStepAsync(await ChallengeAsync(), CodeAt(secret, 1))).StatusCode);
    }

    [Fact]
    public async Task Simultaneous_uses_of_one_code_open_one_session()
    {
        var (secret, _, _) = await EnableTwoFactorAsync(await ReadSessionAsync(await SignUpAsync()));
        var challenge = await ChallengeAsync();
        var code = CodeAt(secret, 1);

        var responses = await Task.WhenAll(Enumerable.Range(0, 6).Select(_ => SecondStepAsync(challenge, code)));

        Assert.Single(responses, response => response.StatusCode == HttpStatusCode.OK);
        Assert.DoesNotContain(responses, response => (int)response.StatusCode >= 500);
    }

    [Theory]
    [InlineData(-2, false)]
    [InlineData(-1, true)]
    [InlineData(0, true)]
    [InlineData(1, true)]
    [InlineData(2, false)]
    public async Task Code_tolerates_one_window_of_clock_difference(int stepsOff, bool accepted)
    {
        var (secret, _, _) = await EnableTwoFactorAsync(await ReadSessionAsync(await SignUpAsync()));
        _clock.Now += TimeSpan.FromMinutes(2);
        var code = Totp.Code(secret, Totp.StepAt(_clock.Now) + stepsOff);

        var response = await SecondStepAsync(await ChallengeAsync(), code);

        Assert.Equal(accepted ? HttpStatusCode.OK : HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Fifth_wrong_code_locks_the_account_and_the_right_password_does_not_reset_the_count()
    {
        var (secret, _, session) = await EnableTwoFactorAsync(await ReadSessionAsync(await SignUpAsync()));
        for (var attempt = 0; attempt < 4; attempt++)
        {
            // A senha certa a cada vez: quem a tem não ganha tentativas novas.
            await AssertErrorAsync(
                await SecondStepAsync(await ChallengeAsync(), "000000"),
                HttpStatusCode.BadRequest, "two_factor_invalid");
        }

        var challenge = await ChallengeAsync();
        await AssertErrorAsync(
            await SecondStepAsync(challenge, "AAAA-AAAA-AAAA-AAAA"), HttpStatusCode.TooManyRequests, "too_many_attempts");

        await AssertErrorAsync(
            await SecondStepAsync(challenge, CodeAt(secret, 1)), HttpStatusCode.TooManyRequests, "too_many_attempts");
        await AssertErrorAsync(await SignInAsync(Password), HttpStatusCode.TooManyRequests, "too_many_attempts");
        Assert.Equal(HttpStatusCode.OK, (await RefreshAsync(session.RefreshToken)).StatusCode);
        _clock.Now += TimeSpan.FromMinutes(15);
        Assert.Equal(HttpStatusCode.OK, (await SecondStepAsync(await ChallengeAsync(), CodeAt(secret))).StatusCode);
    }

    [Fact]
    public async Task Signing_in_with_the_code_resets_the_failed_attempts()
    {
        var (secret, _, _) = await EnableTwoFactorAsync(await ReadSessionAsync(await SignUpAsync()));
        for (var attempt = 0; attempt < 4; attempt++)
        {
            await SecondStepAsync(await ChallengeAsync(), "000000");
        }

        await SignInWithCodeAsync(secret, 1);

        await AssertErrorAsync(
            await SecondStepAsync(await ChallengeAsync(), "000000"), HttpStatusCode.BadRequest, "two_factor_invalid");
    }

    [Fact]
    public async Task Recovery_code_signs_in_once_however_it_is_typed()
    {
        var (_, recoveryCodes, session) = await EnableTwoFactorAsync(await ReadSessionAsync(await SignUpAsync()));
        var typed = recoveryCodes[3].ToLowerInvariant().Replace('-', ' ');

        var signedIn = await ReadSessionAsync(await SecondStepAsync(await ChallengeAsync(), typed));

        Assert.Equal(new TwoFactorStatus(true, 9), await StatusAsync(signedIn));
        await AssertErrorAsync(
            await SecondStepAsync(await ChallengeAsync(), recoveryCodes[3]),
            HttpStatusCode.BadRequest, "two_factor_invalid");
        Assert.Equal(HttpStatusCode.OK, (await SecondStepAsync(await ChallengeAsync(), recoveryCodes[4])).StatusCode);
        // Entrar com código de recuperação não derruba a sessão que já estava aberta.
        Assert.Equal(HttpStatusCode.OK, (await RefreshAsync(session.RefreshToken)).StatusCode);
    }

    [Fact]
    public async Task New_password_by_link_does_not_turn_two_factor_off()
    {
        var (secret, _, _) = await EnableTwoFactorAsync(await ReadSessionAsync(await SignUpAsync()));
        await PostAsync("password-reset", new { email = _email });

        (await ResetAsync(await LastTokenAsync(), "senha-nova-2")).EnsureSuccessStatusCode();

        var first = await SignInAsync("senha-nova-2");
        Assert.Equal(HttpStatusCode.Accepted, first.StatusCode);
        var challenge = (await first.Content.ReadFromJsonAsync<TwoFactorChallenge>(Cancellation))!.Challenge;
        Assert.Equal(HttpStatusCode.OK, (await SecondStepAsync(challenge, CodeAt(secret, 1))).StatusCode);
    }

    [Theory]
    [InlineData("""{"challenge": "x"}""")]
    [InlineData("""{"code": "123456"}""")]
    [InlineData("""{"challenge": "x", "code": null}""")]
    [InlineData("""{"challenge": "x", "code": "12345678901234567890123456789012345678901"}""")]
    public async Task Malformed_second_step_is_a_validation_error(string json)
    {
        using var content = new StringContent(json, System.Text.Encoding.UTF8, "application/json");

        var response = await SendAsync(HttpMethod.Post, "sign-in/two-factor", null, content);

        await AssertErrorAsync(response, HttpStatusCode.BadRequest, "validation");
    }

    /// <returns>O pedido que a senha certa devolve a quem tem segundo fator.</returns>
    private async Task<string> ChallengeAsync()
    {
        var response = await SignInAsync(Password);
        Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<TwoFactorChallenge>(Cancellation))!.Challenge;
    }

    private Task<HttpResponseMessage> SecondStepAsync(string challenge, string code) =>
        PostAsync("sign-in/two-factor", new { challenge, code });

    private async Task<Session> SignInWithCodeAsync(byte[] secret, int stepsAhead) =>
        await ReadSessionAsync(await SecondStepAsync(await ChallengeAsync(), CodeAt(secret, stepsAhead)));
}
