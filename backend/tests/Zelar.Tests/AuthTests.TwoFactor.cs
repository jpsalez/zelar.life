using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Zelar.Api.Data;
using Zelar.Api.Modules.Auth;

namespace Zelar.Tests;

/// <summary>Ativar, desativar e os códigos de recuperação. Entrar em dois passos está em AuthTests.TwoFactorSignIn.cs.</summary>
public sealed partial class AuthTests
{
    private const string Base32Alphabet = "ABCDEFGHIJKLMNOPQRSTUVWXYZ234567";

    [Fact]
    public async Task Two_factor_only_counts_after_the_password_and_a_first_code()
    {
        var session = await ReadSessionAsync(await SignUpAsync());

        await AssertErrorAsync(
            await PostAsync("two-factor/setup", new { password = "errada" }, session),
            HttpStatusCode.BadRequest, "two_factor_invalid");
        var setup = await SetUpAsync(session);
        Assert.Equal(HttpStatusCode.OK, (await SignInAsync(Password)).StatusCode);
        await AssertErrorAsync(
            await PostAsync("two-factor/enable", new { code = "000000" }, session),
            HttpStatusCode.BadRequest, "two_factor_invalid");
        Assert.False((await StatusAsync(session)).Enabled);

        var enabled = await PostAsync("two-factor/enable", new { code = CodeAt(setup) }, session);

        Assert.Equal(HttpStatusCode.OK, enabled.StatusCode);
        Assert.True(enabled.Headers.CacheControl?.NoStore);
        var result = (await enabled.Content.ReadFromJsonAsync<TwoFactorEnabled>(Cancellation))!;
        Assert.Equal(10, result.RecoveryCodes.Distinct().Count());
        Assert.All(result.RecoveryCodes, code => Assert.Matches("^([A-Z2-9]{4}-){3}[A-Z2-9]{4}$", code));
        Assert.Equal(new TwoFactorStatus(true, 10), await StatusAsync(result.Session));
        Assert.Equal(HttpStatusCode.Accepted, (await SignInAsync(Password)).StatusCode);
    }

    [Fact]
    public async Task Setup_is_refused_when_already_enabled_and_enable_when_nothing_is_pending()
    {
        var session = await ReadSessionAsync(await SignUpAsync());
        await AssertErrorAsync(
            await PostAsync("two-factor/enable", new { code = "123456" }, session),
            HttpStatusCode.Conflict, "two_factor_not_pending");
        var (_, _, current) = await EnableTwoFactorAsync(session);

        await AssertErrorAsync(
            await PostAsync("two-factor/setup", new { password = Password }, current),
            HttpStatusCode.Conflict, "two_factor_enabled");
        await AssertErrorAsync(
            await PostAsync("two-factor/enable", new { code = "123456" }, current),
            HttpStatusCode.Conflict, "two_factor_not_pending");
    }

    [Fact]
    public async Task A_new_setup_replaces_the_secret_of_one_never_confirmed()
    {
        var session = await ReadSessionAsync(await SignUpAsync());
        var abandoned = await SetUpAsync(session);
        var setup = await SetUpAsync(session);

        Assert.NotEqual(abandoned, setup);
        await AssertErrorAsync(
            await PostAsync("two-factor/enable", new { code = CodeAt(abandoned) }, session),
            HttpStatusCode.BadRequest, "two_factor_invalid");
        Assert.Equal(
            HttpStatusCode.OK, (await PostAsync("two-factor/enable", new { code = CodeAt(setup) }, session)).StatusCode);
    }

    [Fact]
    public async Task Wrong_codes_when_enabling_count_in_the_sign_in_lock()
    {
        var session = await ReadSessionAsync(await SignUpAsync());
        var setup = await SetUpAsync(session);
        for (var attempt = 0; attempt < 4; attempt++)
        {
            await AssertErrorAsync(
                await PostAsync("two-factor/enable", new { code = "000000" }, session),
                HttpStatusCode.BadRequest, "two_factor_invalid");
        }

        await AssertErrorAsync(
            await PostAsync("two-factor/enable", new { code = "000000" }, session),
            HttpStatusCode.TooManyRequests, "too_many_attempts");

        await AssertErrorAsync(
            await PostAsync("two-factor/enable", new { code = CodeAt(setup) }, session),
            HttpStatusCode.TooManyRequests, "too_many_attempts");
        Assert.False((await StatusAsync(session)).Enabled);
    }

    [Fact]
    public async Task Pending_setup_expires_after_10_minutes_and_the_job_removes_it()
    {
        var session = await ReadSessionAsync(await SignUpAsync());
        var onTime = await SetUpAsync(session);
        _clock.Now += TimeSpan.FromMinutes(10) - TimeSpan.FromSeconds(1);
        await RunJobsAsync();
        var (_, _, enabled) = await EnableWithAsync(session, onTime);
        (await PostAsync("two-factor/disable", new { password = Password, code = CodeAt(onTime, 1) }, enabled))
            .EnsureSuccessStatusCode();
        session = await ReadSessionAsync(await SignInAsync(Password));

        var late = await SetUpAsync(session);
        _clock.Now += TimeSpan.FromMinutes(10);

        await AssertErrorAsync(
            await PostAsync("two-factor/enable", new { code = CodeAt(late) }, session),
            HttpStatusCode.Conflict, "two_factor_not_pending");
        await using var scope = _api.Services.CreateAsyncScope();
        var database = scope.ServiceProvider.GetRequiredService<ZelarDbContext>();
        Assert.True(await database.TwoFactors.AnyAsync(Cancellation));
        await RunJobsAsync();
        Assert.False(await database.TwoFactors.AnyAsync(Cancellation));
        // A ativada não é pendente: o trabalho não a toca.
        await EnableTwoFactorAsync(session);
        _clock.Now += TimeSpan.FromMinutes(11);
        await RunJobsAsync();
        Assert.True(await database.TwoFactors.AnyAsync(Cancellation));
    }

    [Fact]
    public async Task Enabling_and_disabling_end_the_other_sessions_and_keep_the_one_that_asked()
    {
        var session = await ReadSessionAsync(await SignUpAsync());
        var other = await ReadSessionAsync(await SignInAsync(Password));

        var (secret, _, current) = await EnableTwoFactorAsync(session);

        Assert.Equal(HttpStatusCode.Unauthorized, (await RefreshAsync(other.RefreshToken)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await RefreshAsync(session.RefreshToken)).StatusCode);
        current = await ReadSessionAsync(await RefreshAsync(current.RefreshToken));
        other = await SignInWithCodeAsync(secret, 1);

        var disabled = await ReadSessionAsync(await PostAsync(
            "two-factor/disable", new { password = Password, code = CodeAt(secret, 2) }, current));

        Assert.Equal(HttpStatusCode.Unauthorized, (await RefreshAsync(other.RefreshToken)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await RefreshAsync(current.RefreshToken)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await RefreshAsync(disabled.RefreshToken)).StatusCode);
        Assert.False((await StatusAsync(disabled)).Enabled);
        Assert.Equal(HttpStatusCode.OK, (await SignInAsync(Password)).StatusCode);
    }

    [Theory]
    [InlineData("two-factor/disable")]
    [InlineData("two-factor/recovery-codes")]
    public async Task Disabling_and_new_recovery_codes_need_the_password_and_a_code(string route)
    {
        var (secret, _, session) = await EnableTwoFactorAsync(await ReadSessionAsync(await SignUpAsync()));

        var wrongPassword = await PostAsync(route, new { password = "errada", code = CodeAt(secret, 1) }, session);
        var wrongCode = await PostAsync(route, new { password = Password, code = "000000" }, session);
        var noCode = await PostAsync(route, new { password = Password }, session);

        var detail = (await AssertErrorAsync(wrongPassword, HttpStatusCode.BadRequest, "two_factor_invalid"))
            .GetProperty("detail").GetString();
        Assert.Equal(
            detail,
            (await AssertErrorAsync(wrongCode, HttpStatusCode.BadRequest, "two_factor_invalid"))
                .GetProperty("detail").GetString());
        await AssertErrorAsync(noCode, HttpStatusCode.BadRequest, "validation");
        Assert.Equal(new TwoFactorStatus(true, 10), await StatusAsync(session));
        // O código que acompanhou a senha errada não foi gasto.
        Assert.Equal(
            HttpStatusCode.OK,
            (await PostAsync(route, new { password = Password, code = CodeAt(secret, 1) }, session)).StatusCode);
    }

    [Fact]
    public async Task Wrong_proofs_of_a_signed_in_account_count_in_the_sign_in_lock()
    {
        var (secret, _, session) = await EnableTwoFactorAsync(await ReadSessionAsync(await SignUpAsync()));
        for (var attempt = 0; attempt < 4; attempt++)
        {
            await PostAsync("two-factor/disable", new { password = Password, code = "000000" }, session);
        }

        await AssertErrorAsync(
            await PostAsync("two-factor/disable", new { password = Password, code = "000000" }, session),
            HttpStatusCode.TooManyRequests, "too_many_attempts");

        await AssertErrorAsync(
            await PostAsync("two-factor/disable", new { password = Password, code = CodeAt(secret, 1) }, session),
            HttpStatusCode.TooManyRequests, "too_many_attempts");
        await AssertErrorAsync(await SignInAsync(Password), HttpStatusCode.TooManyRequests, "too_many_attempts");
        Assert.True((await StatusAsync(session)).Enabled);
    }

    [Fact]
    public async Task New_recovery_codes_replace_the_old_ones_without_ending_sessions()
    {
        var (secret, old, session) = await EnableTwoFactorAsync(await ReadSessionAsync(await SignUpAsync()));

        var renewed = await PostAsync(
            "two-factor/recovery-codes", new { password = Password, code = CodeAt(secret, 1) }, session);

        Assert.True(renewed.Headers.CacheControl?.NoStore);
        var codes = (await renewed.Content.ReadFromJsonAsync<RecoveryCodes>(Cancellation))!.Codes;
        Assert.Equal(10, codes.Except(old).Count());
        Assert.Equal(HttpStatusCode.OK, (await RefreshAsync(session.RefreshToken)).StatusCode);
        await AssertErrorAsync(
            await SecondStepAsync(await ChallengeAsync(), old[0]), HttpStatusCode.BadRequest, "two_factor_invalid");
        Assert.Equal(HttpStatusCode.OK, (await SecondStepAsync(await ChallengeAsync(), codes[0])).StatusCode);
    }

    [Fact]
    public async Task Secret_is_stored_encrypted_recovery_codes_hashed_and_the_audit_has_no_content()
    {
        var session = await ReadSessionAsync(await SignUpAsync());
        using var create = new HttpRequestMessage(HttpMethod.Post, "/api/v1/patients")
        {
            Content = JsonContent.Create(NewPatient()),
            Headers = { Authorization = new("Bearer", session.AccessToken) },
        };
        (await _client.SendAsync(create, Cancellation)).EnsureSuccessStatusCode();

        var (secret, recoveryCodes, current) = await EnableTwoFactorAsync(session);

        await using var scope = _api.Services.CreateAsyncScope();
        var database = scope.ServiceProvider.GetRequiredService<ZelarDbContext>();
        var stored = await database.TwoFactors.SingleAsync(Cancellation);
        Assert.DoesNotContain(Convert.ToHexString(secret), Convert.ToHexString(stored.Secret));
        Assert.Equal(10, stored.RecoveryCodeHashes.Length);
        Assert.All(stored.RecoveryCodeHashes, hash => Assert.Equal(64, hash.Length));
        Assert.Equal(Sessions.Hash(recoveryCodes[0].Replace("-", "")), stored.RecoveryCodeHashes[0]);
        (await PostAsync("two-factor/disable", new { password = Password, code = CodeAt(secret, 1) }, current))
            .EnsureSuccessStatusCode();
        var audit = await database.AuditEntries.Where(entry => entry.EntityType == "User")
            .OrderBy(entry => entry.Id).ToListAsync(Cancellation);
        Assert.Equal(["enable_two_factor", "disable_two_factor"], audit.Select(entry => entry.Action));
        Assert.All(audit, entry =>
        {
            Assert.Equal(session.User.Id, entry.ActorUserId);
            Assert.Null(entry.Before);
            Assert.Null(entry.After);
        });
        Assert.False(await database.TwoFactors.AnyAsync(Cancellation));
    }

    [Fact]
    public async Task Two_factor_routes_need_an_account()
    {
        Assert.Equal(HttpStatusCode.Unauthorized, (await SendAsync(HttpMethod.Get, "two-factor", null, null)).StatusCode);
        foreach (var route in new[] { "setup", "enable", "disable", "recovery-codes" })
        {
            var response = await PostAsync($"two-factor/{route}", new { password = Password, code = "123456" });
            Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        }
    }

    private static JsonObject NewPatient() => JsonNode.Parse("""
        {
          "fullName": "Maria Aparecida da Silva",
          "nickname": "Dona Maria",
          "birthDate": "1942-05-03",
          "address": {"street": "R. das Flores, 120", "complement": "", "city": "São Paulo"},
          "consent": {
            "givenAs": "family",
            "givenByName": "Carla Souza",
            "healthData": true,
            "aiProcessing": true,
            "photos": false,
            "declaredLegitimacy": true
          }
        }
        """)!.AsObject();

    private Task<HttpResponseMessage> PostAsync(string route, object body, Session session) =>
        SendAsync(HttpMethod.Post, route, session.AccessToken, JsonContent.Create(body));

    private async Task<TwoFactorStatus> StatusAsync(Session session) =>
        (await (await SendAsync(HttpMethod.Get, "two-factor", session.AccessToken, null))
            .Content.ReadFromJsonAsync<TwoFactorStatus>(Cancellation))!;

    /// <returns>O segredo, como o aplicativo autenticador o guarda.</returns>
    private async Task<byte[]> SetUpAsync(Session session)
    {
        var response = await PostAsync("two-factor/setup", new { password = Password }, session);
        Assert.True(response.Headers.CacheControl?.NoStore);
        var setup = (await response.Content.ReadFromJsonAsync<TwoFactorSetup>(Cancellation))!;
        Assert.Equal(Totp.Uri(setup.Secret, _email), setup.Uri);
        return FromBase32(setup.Secret);
    }

    /// <returns>A sessão nova: a que pediu a ativação cai com as outras.</returns>
    private async Task<(byte[] Secret, string[] RecoveryCodes, Session Session)> EnableTwoFactorAsync(
        Session session) => await EnableWithAsync(session, await SetUpAsync(session));

    private async Task<(byte[] Secret, string[] RecoveryCodes, Session Session)> EnableWithAsync(
        Session session, byte[] secret)
    {
        var response = await PostAsync("two-factor/enable", new { code = CodeAt(secret) }, session);
        var enabled = (await response.Content.ReadFromJsonAsync<TwoFactorEnabled>(Cancellation))!;
        return (secret, enabled.RecoveryCodes, enabled.Session);
    }

    /// <summary>O código que o aplicativo mostra <paramref name="stepsAhead"/> janelas depois, com o relógio já lá.</summary>
    private string CodeAt(byte[] secret, int stepsAhead = 0)
    {
        _clock.Now += TimeSpan.FromSeconds(30 * stepsAhead);
        return Totp.Code(secret, Totp.StepAt(_clock.Now));
    }

    private static byte[] FromBase32(string text)
    {
        var bits = string.Concat(text.Select(letter => Convert.ToString(Base32Alphabet.IndexOf(letter), 2).PadLeft(5, '0')));
        return [.. Enumerable.Range(0, bits.Length / 8).Select(index => Convert.ToByte(bits.Substring(index * 8, 8), 2))];
    }
}
