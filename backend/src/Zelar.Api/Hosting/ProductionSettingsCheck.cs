using Zelar.Api.Common;
using Zelar.Api.Modules.Auth;

namespace Zelar.Api.Hosting;

/// <summary>
/// Fora de Development a API não sobe sem a configuração da publicação nem com os valores de desenvolvimento, que
/// estão no repositório. A chave dos links tem a sua conferência em <c>ReportLinkTokens</c>.
/// </summary>
public class ProductionSettingsCheck(
    IConfiguration configuration, IHostEnvironment environment, IEmailSender emailSender) : IHostedService
{
    private const string DevelopmentDatabasePassword = "zelar_dev";

    /// <summary>O que falta, sem o valor de segredo nenhum.</summary>
    public static IEnumerable<string> Problems(IConfiguration configuration, bool emailSimulated)
    {
        // Ninguém receberia o link: todas as contas ficariam trancadas.
        if (emailSimulated && configuration.GetValue<bool>(EmailConfirmation.Required))
        {
            yield return $"{EmailConfirmation.Required} só pode ser ligada com um fornecedor de e-mail.";
        }

        var database = configuration.GetConnectionString("Zelar");
        if (string.IsNullOrWhiteSpace(database))
        {
            yield return "ConnectionStrings:Zelar não foi configurada.";
        }
        else if (database.Contains(DevelopmentDatabasePassword, StringComparison.Ordinal))
        {
            yield return "ConnectionStrings:Zelar usa a senha de desenvolvimento.";
        }

        if (!Uri.TryCreate(configuration["App:WebUrl"], UriKind.Absolute, out var site)
            || site.Scheme != Uri.UriSchemeHttps)
        {
            yield return "App:WebUrl precisa ser o endereço público do site, em https.";
        }

        foreach (var folder in new[] { PersistedKeys.Path, "Files:Path" })
        {
            if (string.IsNullOrWhiteSpace(configuration[folder]))
            {
                yield return $"{folder} precisa apontar para uma pasta que sobreviva à troca de versão.";
            }
        }
    }

    public Task StartAsync(CancellationToken cancellationToken)
    {
        var problems = environment.IsDevelopment() ? [] : Problems(configuration, emailSender is FakeEmailSender).ToList();
        return problems.Count == 0
            ? Task.CompletedTask
            : throw new InvalidOperationException($"A API não sobe assim: {string.Join(' ', problems)}");
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
