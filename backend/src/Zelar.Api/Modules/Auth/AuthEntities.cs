namespace Zelar.Api.Modules.Auth;

public class User
{
    public Guid Id { get; init; } = Guid.CreateVersion7();
    public required string Name { get; set; }
    public required string Email { get; set; }
    public string PasswordHash { get; set; } = "";
    public required string Phone { get; set; }
    public required DateTimeOffset TermsAcceptedAt { get; init; }
    public DateTimeOffset? EmailConfirmedAt { get; set; }

    /// <summary>Os e-mails de confirmação enviados nas últimas 24 h: um por minuto e cinco por dia.</summary>
    public DateTimeOffset[] ConfirmationsSentAt { get; set; } = [];
    public required DateTimeOffset CreatedAt { get; init; }
}

public class RefreshToken
{
    public Guid Id { get; init; } = Guid.CreateVersion7();
    public required Guid UserId { get; init; }
    public required string TokenHash { get; init; }
    public required DateTimeOffset ExpiresAt { get; init; }
    public DateTimeOffset? RevokedAt { get; set; }
    public Guid? ReplacedById { get; set; }
}

/// <summary>Senhas erradas seguidas para um e-mail, tenha ele conta ou não. Do e-mail fica só o HMAC.</summary>
public class SignInFailure
{
    public required string EmailHash { get; init; }
    public required int Count { get; init; }
    public required DateTimeOffset ExpiresAt { get; init; }
}

public class PasswordReset
{
    public Guid Id { get; init; } = Guid.CreateVersion7();
    public required Guid UserId { get; init; }
    public required string TokenHash { get; init; }
    public required DateTimeOffset ExpiresAt { get; init; }
    public DateTimeOffset? UsedAt { get; set; }
}

/// <summary>
/// O segundo fator de uma conta. Sem <see cref="EnabledAt"/>, é uma ativação começada e ainda não confirmada, que
/// não vale para entrar.
/// </summary>
public class TwoFactor
{
    public required Guid UserId { get; init; }

    /// <summary>O segredo do aplicativo autenticador, cifrado com as chaves do servidor.</summary>
    public required byte[] Secret { get; set; }
    public DateTimeOffset? EnabledAt { get; set; }

    /// <summary>Até quando a ativação começada pode ser confirmada.</summary>
    public DateTimeOffset? PendingUntil { get; set; }

    /// <summary>A janela do último código aceito: o mesmo código, ou um mais antigo, não vale de novo.</summary>
    public long LastStep { get; set; }
    public string[] RecoveryCodeHashes { get; set; } = [];

    /// <summary>Quem acertou a senha e ainda deve o código: um pedido por conta, de vida curta.</summary>
    public string? ChallengeHash { get; set; }
    public DateTimeOffset? ChallengeExpiresAt { get; set; }
}
