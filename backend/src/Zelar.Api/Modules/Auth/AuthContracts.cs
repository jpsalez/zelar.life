using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;

namespace Zelar.Api.Modules.Auth;

public record SignUpRequest(
    [Required(ErrorMessage = "Informe o nome.")]
    [StringLength(120, ErrorMessage = "Use até 120 caracteres.")]
    string Name,
    [Required(ErrorMessage = "Informe o e-mail.")]
    [EmailAddress(ErrorMessage = "Informe um e-mail válido.")]
    [StringLength(254, ErrorMessage = "Informe um e-mail válido.")]
    string Email,
    [Required(ErrorMessage = "Informe o celular.")]
    [RegularExpression("^[^0-9]*([0-9][^0-9]*){10,11}$", ErrorMessage = "Informe o celular com DDD.")]
    string Phone,
    [Required(ErrorMessage = "Informe a senha.")]
    [StringLength(128, MinimumLength = 8, ErrorMessage = "A senha precisa ter de 8 a 128 caracteres.")]
    string Password,
    [AllowedValues(true, ErrorMessage = "Aceite os termos para continuar.")]
    bool AcceptedTerms,
    string? InviteCode = null);

public record SignInRequest(
    [Required(ErrorMessage = "Informe o e-mail.")]
    [StringLength(254, ErrorMessage = "Informe um e-mail válido.")]
    string Email,
    [Required(ErrorMessage = "Informe a senha.")]
    [StringLength(128, ErrorMessage = "Use até 128 caracteres.")]
    string Password);

public record RefreshTokenRequest([Required] string RefreshToken);

public record PasswordResetRequest(
    [Required(ErrorMessage = "Informe o e-mail.")]
    [StringLength(254, ErrorMessage = "Informe um e-mail válido.")]
    string Email);

public record NewPasswordRequest(
    [Required] string Token,
    [Required(ErrorMessage = "Informe a senha.")]
    [StringLength(128, MinimumLength = 8, ErrorMessage = "A senha precisa ter de 8 a 128 caracteres.")]
    string Password);

public record ConfirmEmailRequest([Required] string Token);

public record UserResponse(Guid Id, string Name, string Email, string Phone, bool EmailConfirmed)
{
    public static UserResponse From(User user) =>
        new(user.Id, user.Name, user.Email, user.Phone, user.EmailConfirmedAt is not null);
}

/// <param name="RefreshToken">Só vem para quem pediu a renovação pelo corpo; no site ela vai no cookie.</param>
public record Session(
    string AccessToken,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? RefreshToken,
    UserResponse User);

/// <summary>A resposta de entrar para a conta com segundo fator: a senha está certa e falta o código.</summary>
public record TwoFactorChallenge(string Challenge);

public record TwoFactorSignInRequest(
    [Required] string Challenge,
    [Required(ErrorMessage = "Informe o código.")]
    [StringLength(40, ErrorMessage = "Informe o código.")]
    string Code);

public record TwoFactorSetupRequest(
    [Required(ErrorMessage = "Informe a senha.")]
    [StringLength(128, ErrorMessage = "Use até 128 caracteres.")]
    string Password);

public record TwoFactorCodeRequest(
    [Required(ErrorMessage = "Informe o código.")]
    [StringLength(40, ErrorMessage = "Informe o código.")]
    string Code);

public record TwoFactorProofRequest(
    [Required(ErrorMessage = "Informe a senha.")]
    [StringLength(128, ErrorMessage = "Use até 128 caracteres.")]
    string Password,
    [Required(ErrorMessage = "Informe o código.")]
    [StringLength(40, ErrorMessage = "Informe o código.")]
    string Code);

public record TwoFactorStatus(bool Enabled, int RecoveryCodesLeft);

/// <param name="Secret">A chave em base 32, para quem não lê o QR.</param>
/// <param name="Uri">O conteúdo do QR.</param>
public record TwoFactorSetup(string Secret, string Uri);

public record RecoveryCodes(string[] Codes);

/// <summary>Ativar derruba as outras sessões: a de quem ativou vem nova, com os códigos de recuperação.</summary>
public record TwoFactorEnabled(Session Session, string[] RecoveryCodes);
