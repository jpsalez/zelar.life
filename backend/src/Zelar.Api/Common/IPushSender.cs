using Zelar.Api.Modules.Inbox;

namespace Zelar.Api.Common;

/// <summary>Sem título é um aviso silencioso ao app. Nada aqui leva dado de saúde nem texto livre.</summary>
public record PushMessage(
    string PushToken, PushSignal Signal, string? Title, bool Alarm, Guid InboxItemId, Guid PatientId, string Link,
    string Tag);

public enum PushResult
{
    Sent,
    InvalidToken,
}

public interface IPushSender
{
    /// <summary>Falha passageira é exceção.</summary>
    Task<PushResult> SendAsync(PushMessage message, CancellationToken cancellationToken);
}

/// <summary>Envio simulado sem as chaves de <see cref="WebPushOptions"/>.</summary>
public class FakePushSender(ILogger<FakePushSender> logger) : IPushSender
{
    public Task<PushResult> SendAsync(PushMessage message, CancellationToken cancellationToken)
    {
        // O título leva o apelido do paciente, e o token identifica o aparelho: nenhum vai para o log.
        logger.LogInformation("Push simulado: {Signal} do aviso {ItemId}", message.Signal, message.InboxItemId);
        return Task.FromResult(PushResult.Sent);
    }
}
