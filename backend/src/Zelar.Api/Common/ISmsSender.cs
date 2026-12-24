namespace Zelar.Api.Common;

/// <summary>O id do envio serve de chave para o fornecedor não repetir. O texto não leva dado de saúde.</summary>
public record SmsMessage(Guid DeliveryId, string Phone, string Text);

public interface ISmsSender
{
    /// <summary>Falha é exceção.</summary>
    Task SendAsync(SmsMessage message, CancellationToken cancellationToken);
}

/// <summary>Envio simulado até haver fornecedor.</summary>
public class FakeSmsSender(ILogger<FakeSmsSender> logger) : ISmsSender
{
    public Task SendAsync(SmsMessage message, CancellationToken cancellationToken)
    {
        // O texto leva o apelido do paciente, e o número inteiro identifica a pessoa: nenhum vai para o log.
        logger.LogInformation(
            "SMS simulado: envio {DeliveryId} para o final {PhoneEnd}", message.DeliveryId, message.Phone[^4..]);
        return Task.CompletedTask;
    }
}
