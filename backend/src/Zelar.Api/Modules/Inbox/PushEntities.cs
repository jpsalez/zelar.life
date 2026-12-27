namespace Zelar.Api.Modules.Inbox;

public enum DeliveryChannel
{
    Push,
    Sms,
    Email,
}

public enum DeliveryStatus
{
    Queued,
    Sent,
    Failed,
    Canceled,
}

/// <summary>Além do aviso, a emergência manda calar o alarme e contar que acabou.</summary>
public enum PushSignal
{
    Notice,
    StopAlarm,
    EmergencyClosed,
}

/// <summary>Um envio de um item para fora do app.</summary>
public class Delivery
{
    public Guid Id { get; init; } = Guid.CreateVersion7();
    public required Guid InboxItemId { get; init; }
    public required DeliveryChannel Channel { get; init; }
    /// <summary>Sem chave estrangeira: sair da conta não pode derrubar quem está criando um aviso.</summary>
    public Guid? DeviceId { get; init; }
    public PushSignal Signal { get; init; }
    public DeliveryStatus Status { get; set; }
    public int Attempts { get; set; }
    public required DateTimeOffset NextAttemptAt { get; set; }
    public DateTimeOffset? SentAt { get; set; }
    public string? Error { get; set; }
}

/// <summary>O aparelho que recebe os avisos de quem está com a conta aberta nele.</summary>
public class Device
{
    public const string Android = "android";
    public const string Web = "web";

    public Guid Id { get; init; } = Guid.CreateVersion7();
    public required Guid UserId { get; init; }
    public required string PushToken { get; init; }
    public required string Platform { get; init; }
    public required string AppVersion { get; init; }
    public required DateTimeOffset LastSeenAt { get; init; }

    /// <summary>Quando o provedor recusou o token. Registrar de novo o reativa.</summary>
    public DateTimeOffset? RevokedAt { get; set; }
}
