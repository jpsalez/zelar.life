using System.Net;
using System.Net.Mail;
using Microsoft.Extensions.Options;

namespace Zelar.Api.Common;

/// <summary>Sem <c>Host</c>, o envio é simulado.</summary>
public class EmailOptions
{
    public string? Host { get; set; }
    public int Port { get; set; } = 587;
    public string? User { get; set; }
    public string? Password { get; set; }

    /// <summary>"Zelar &lt;avisos@dominio&gt;" ou só o endereço.</summary>
    public string? From { get; set; }
}

/// <summary>Qualquer fornecedor que fale SMTP com STARTTLS (porta 587).</summary>
public class SmtpEmailSender(IOptions<EmailOptions> options) : IEmailSender
{
    // A fila é uma só: um servidor que para de responder não pode segurar os e-mails seguintes.
    private static readonly TimeSpan Deadline = TimeSpan.FromSeconds(30);

    public async Task SendAsync(string to, string subject, string body, CancellationToken cancellationToken)
    {
        var settings = options.Value;
        using var client = new SmtpClient(settings.Host, settings.Port)
        {
            EnableSsl = true,
            Credentials = new NetworkCredential(settings.User, settings.Password),
        };
        using var message = new MailMessage(new MailAddress(settings.From!), new MailAddress(to))
        {
            Subject = subject,
            Body = body,
        };
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        deadline.CancelAfter(Deadline);
        await client.SendMailAsync(message, deadline.Token);
    }
}
