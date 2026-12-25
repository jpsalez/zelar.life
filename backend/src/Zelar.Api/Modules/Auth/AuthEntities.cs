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
