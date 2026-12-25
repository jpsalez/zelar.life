using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Logging;

namespace Zelar.Tests;

public class ReportLinkLogTests(ApiFactory factory)
{
    [Fact]
    public async Task C9_2_Token_do_link_fora_do_log_mesmo_com_tudo_ligado()
    {
        var logs = new CapturedLogs();
        using var api = factory.CreateIsolated(builder => builder
            .UseSetting("Logging:LogLevel:Default", "Trace")
            // O appsettings.json baixa estes dois; aqui interessa o que sairia com tudo ligado.
            .UseSetting("Logging:LogLevel:Microsoft.AspNetCore", "Trace")
            .UseSetting("Logging:LogLevel:Microsoft.EntityFrameworkCore", "Trace")
            .ConfigureLogging(logging => logging.AddProvider(logs)));
        using var client = api.CreateClient();
        const string token = "token-secreto-do-link";

        await client.GetAsync($"/r/{token}", TestContext.Current.CancellationToken);

        Assert.NotEmpty(logs.Lines);
        Assert.DoesNotContain(logs.Lines, line => line.Contains(token));
    }
}
