namespace Zelar.Api.Common;

public interface IEmailSender
{
    Task SendAsync(string to, string subject, string body, CancellationToken cancellationToken);
}

/// <summary>Envio simulado sem <c>Email:Host</c>.</summary>
public class FakeEmailSender(ILogger<FakeEmailSender> logger, IHostEnvironment environment) : IEmailSender
{
    public Task SendAsync(string to, string subject, string body, CancellationToken cancellationToken)
    {
        // O corpo leva links com segredo: só aparece na máquina de quem desenvolve.
        logger.LogInformation(
            "E-mail simulado: {Subject} {Body}", subject, environment.IsDevelopment() ? body : "(omitido)");
        return Task.CompletedTask;
    }
}
