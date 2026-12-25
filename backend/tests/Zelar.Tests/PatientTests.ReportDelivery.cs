using System.Net;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Zelar.Api.Modules.Reports;

namespace Zelar.Tests;

public sealed partial class PatientTests
{
    [Fact]
    public async Task Pdf_sem_vez_na_fila_responde_busy()
    {
        var (team, _) = await ReportTeamAsync();
        var (report, url) = await LinkedAsync(team.Owner, team.PatientId);
        var queue = _api.Services.GetRequiredService<ReportPdfQueue>();
        queue.MaxWait = TimeSpan.FromMilliseconds(50);
        var first = await queue.EnterAsync(Cancellation);
        using var second = await queue.EnterAsync(Cancellation);

        foreach (var response in new[] { await GetPdfAsync(team.Owner, report), await OpenAsync(url) })
        {
            await AssertErrorAsync(response, HttpStatusCode.ServiceUnavailable, "busy");
        }

        first.Dispose();
        Assert.Equal(HttpStatusCode.OK, (await OpenAsync(url)).StatusCode);
    }

    [Fact]
    public async Task C9_2_Link_valido_nao_deixa_o_token_no_log()
    {
        var (team, _) = await ReportTeamAsync();
        var (_, url) = await LinkedAsync(team.Owner, team.PatientId);
        var logs = new CapturedLogs();
        // Sem o filtro dos outros testes, que passa por cima dos da aplicação, e com o resto todo ligado.
        using var api = _api.WithWebHostBuilder(builder => builder
            .UseSetting("Logging:LogLevel:Default", "Trace")
            .UseSetting("Logging:LogLevel:Microsoft.AspNetCore", "Trace")
            .UseSetting("Logging:LogLevel:Microsoft.EntityFrameworkCore", "Trace")
            .ConfigureLogging(logging => logging.AddProvider(logs))
            .ConfigureTestServices(services => services.PostConfigure<LoggerFilterOptions>(options =>
            {
                foreach (var rule in options.Rules.Where(
                    rule => rule.ProviderName == typeof(CapturedLogs).FullName).ToList())
                {
                    options.Rules.Remove(rule);
                }
            })));
        using var anonymous = api.CreateClient();

        var response = await anonymous.GetAsync(new Uri(url).AbsolutePath, Cancellation);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains(logs.Lines, line => line.Contains("INSERT INTO \"AuditEntries\""));
        Assert.DoesNotContain(logs.Lines, line => line.Contains(url.Split('/')[^1]));
    }
}
