using System.Net;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Zelar.Api.Common;
using Zelar.Api.Data;
using Zelar.Api.Jobs;
using Zelar.Api.Modules.Auth;

namespace Zelar.Tests;

public sealed partial class AuthTests
{
    private const string NoAccount = "ninguem@exemplo.com";

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Fifth_wrong_password_locks_the_email_for_15_minutes_with_or_without_account(bool hasAccount)
    {
        await SignUpAsync();
        var email = hasAccount ? _email : NoAccount;
        for (var attempt = 0; attempt < 4; attempt++)
        {
            await AssertErrorAsync(await SignInAsync("errada", email), HttpStatusCode.Unauthorized, "unauthenticated");
        }

        var locked = await AssertErrorAsync(
            await SignInAsync("errada", email), HttpStatusCode.TooManyRequests, "too_many_attempts");
        Assert.Equal("Muitas tentativas. Tente de novo em 15 min.", locked.GetProperty("detail").GetString());
        _clock.Now += TimeSpan.FromMinutes(14);
        await AssertErrorAsync(await SignInAsync(Password, email), HttpStatusCode.TooManyRequests, "too_many_attempts");
        _clock.Now += TimeSpan.FromMinutes(1);

        var expected = hasAccount ? HttpStatusCode.OK : HttpStatusCode.Unauthorized;
        Assert.Equal(expected, (await SignInAsync(Password, email)).StatusCode);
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
    public async Task Failures_older_than_the_lock_time_do_not_count()
    {
        await SignUpAsync();
        for (var attempt = 0; attempt < 4; attempt++)
        {
            await SignInAsync("errada");
        }

        _clock.Now += TimeSpan.FromMinutes(15);

        Assert.Equal(HttpStatusCode.Unauthorized, (await SignInAsync("errada")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await SignInAsync(Password)).StatusCode);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Simultaneous_guesses_do_not_get_past_the_limit(bool hasAccount)
    {
        await SignUpAsync();
        var email = hasAccount ? _email : NoAccount;

        var responses = await Task.WhenAll(Enumerable.Range(0, 12).Select(_ => SignInAsync("errada", email)));

        Assert.Equal(4, responses.Count(response => response.StatusCode == HttpStatusCode.Unauthorized));
        Assert.Equal(8, responses.Count(response => response.StatusCode == HttpStatusCode.TooManyRequests));
    }

    [Fact]
    public async Task Right_password_among_simultaneous_wrong_ones_never_fails_the_server()
    {
        await SignUpAsync();

        var responses = await Task.WhenAll(
            Enumerable.Range(0, 8).Select(attempt => SignInAsync(attempt % 2 == 0 ? "errada" : Password)));

        Assert.DoesNotContain(responses, response => (int)response.StatusCode >= 500);
        Assert.Equal(HttpStatusCode.OK, (await SignInAsync(Password)).StatusCode);
    }

    [Fact]
    public async Task Lock_does_not_end_the_sessions_already_open()
    {
        var session = await ReadSessionAsync(await SignUpAsync());
        for (var attempt = 0; attempt < 5; attempt++)
        {
            await SignInAsync("errada");
        }

        Assert.Equal(HttpStatusCode.OK, (await RefreshAsync(session.RefreshToken)).StatusCode);
    }

    [Fact]
    public async Task Failure_keeps_only_the_hash_of_the_email_and_the_job_removes_it_when_it_expires()
    {
        await SignInAsync("errada", NoAccount);
        await using var scope = _api.Services.CreateAsyncScope();
        var database = scope.ServiceProvider.GetRequiredService<ZelarDbContext>();
        var failure = await database.SignInFailures.SingleAsync(Cancellation);
        Assert.Equal(64, failure.EmailHash.Length);
        // Com chave: o hash puro do e-mail não acha a linha.
        Assert.NotEqual(Sessions.Hash(NoAccount), failure.EmailHash);

        await RunJobsAsync();
        Assert.True(await database.SignInFailures.AnyAsync(Cancellation));
        _clock.Now += TimeSpan.FromMinutes(15);
        await RunJobsAsync();

        Assert.False(await database.SignInFailures.AnyAsync(Cancellation));
    }

    [Fact]
    public async Task Limit_and_lock_time_come_from_the_configuration()
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Auth:MaxFailedSignIns"] = "2",
            ["Auth:SignInLockMinutes"] = "3",
            ["Reports:LinkKey"] = "chave-dos-links-so-deste-teste-0123456789",
        }).Build();
        await using var scope = _api.Services.CreateAsyncScope();
        var signInLock = new SignInLock(
            scope.ServiceProvider.GetRequiredService<ZelarDbContext>(), _clock, configuration);

        Assert.Null(await signInLock.FailAsync(NoAccount, Cancellation));
        var locked = await signInLock.FailAsync(NoAccount, Cancellation);

        Assert.Equal("Muitas tentativas. Tente de novo em 3 min.", locked?.Message);
        _clock.Now += TimeSpan.FromMinutes(2);
        await Assert.ThrowsAsync<ApiError>(() => signInLock.EnterAsync(NoAccount, Cancellation));
        _clock.Now += TimeSpan.FromMinutes(1);
        await signInLock.EnterAsync(NoAccount, Cancellation);
    }

    private Task RunJobsAsync() =>
        ActivatorUtilities.CreateInstance<ScheduledJobs>(_api.Services).RunAsync(Cancellation);
}
