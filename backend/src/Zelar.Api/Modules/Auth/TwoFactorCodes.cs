using System.Diagnostics.CodeAnalysis;
using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using Zelar.Api.Data;

namespace Zelar.Api.Modules.Auth;

/// <summary>
/// O segredo do segundo fator, cifrado em repouso, e a conferência dos códigos. Quem chama trava antes a linha do
/// usuário e grava depois: é o que impede o mesmo código de valer em dois pedidos simultâneos.
/// </summary>
public class TwoFactorCodes(
    ZelarDbContext database, TimeProvider clock, IDataProtectionProvider protection, ILogger<TwoFactorCodes> logger)
{
    public static readonly TimeSpan ChallengeLifetime = TimeSpan.FromMinutes(5);
    public static readonly TimeSpan SetupLifetime = TimeSpan.FromMinutes(10);
    private const int RecoveryCodeCount = 10;
    private const int RecoveryCodeLength = 16;
    private const string RecoveryAlphabet = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";
    private readonly IDataProtector _protector = protection.CreateProtector("two-factor-secret");

    /// <summary>
    /// Começa a ativação: o segredo novo substitui o de uma ativação que não foi confirmada. A pendente vence, para
    /// não ficar um segredo esquecido à espera de quem pegue a sessão.
    /// </summary>
    /// <returns>O segredo em base 32, que só agora sai do servidor.</returns>
    public string Begin(Guid userId, TwoFactor? pending)
    {
        var secret = Totp.NewSecret();
        if (pending is null)
        {
            pending = new TwoFactor { UserId = userId, Secret = [] };
            database.Add(pending);
        }

        pending.Secret = _protector.Protect(secret);
        pending.PendingUntil = clock.GetUtcNow() + SetupLifetime;
        return Totp.ToBase32(secret);
    }

    public bool IsPending([NotNullWhen(true)] TwoFactor? twoFactor) =>
        twoFactor is { EnabledAt: null } && twoFactor.PendingUntil > clock.GetUtcNow();

    public static Task PurgeAsync(ZelarDbContext database, DateTimeOffset now, CancellationToken cancellationToken) =>
        database.TwoFactors.Where(entity => entity.EnabledAt == null && entity.PendingUntil <= now)
            .ExecuteDeleteAsync(cancellationToken);

    /// <summary>
    /// Aceita o código do aplicativo (uma janela de tolerância para cada lado, e nunca uma já usada) ou um código
    /// de recuperação, que é gasto.
    /// </summary>
    public bool Accept(TwoFactor twoFactor, string code)
    {
        var typed = new string([.. code.Where(char.IsAsciiLetterOrDigit)]).ToUpperInvariant();
        return typed.Length == 6 ? AcceptFromApp(twoFactor, typed) : SpendRecoveryCode(twoFactor, typed);
    }

    /// <returns>Os códigos novos, que só agora saem do servidor; os anteriores deixam de valer.</returns>
    public string[] NewRecoveryCodes(TwoFactor twoFactor)
    {
        var codes = Enumerable.Range(0, RecoveryCodeCount)
            .Select(_ => RandomNumberGenerator.GetString(RecoveryAlphabet, RecoveryCodeLength)).ToArray();
        twoFactor.RecoveryCodeHashes = [.. codes.Select(Sessions.Hash)];
        return [.. codes.Select(code => string.Join('-', code.Chunk(4).Select(group => new string(group))))];
    }

    /// <summary>Senha certa de quem tem segundo fator: nada de sessão ainda, só o direito de mandar o código.</summary>
    public string NewChallenge(TwoFactor twoFactor)
    {
        var challenge = Sessions.NewSecret();
        twoFactor.ChallengeHash = Sessions.Hash(challenge);
        twoFactor.ChallengeExpiresAt = clock.GetUtcNow() + ChallengeLifetime;
        return challenge;
    }

    private bool AcceptFromApp(TwoFactor twoFactor, string typed)
    {
        byte[] secret;
        try
        {
            secret = _protector.Unprotect(twoFactor.Secret);
        }
        catch (CryptographicException)
        {
            // As chaves do servidor se perderam: resta à pessoa o código de recuperação, que não depende delas.
            logger.LogError("Segredo de segundo fator ilegível: a pasta das chaves (DataProtection:KeysPath) mudou.");
            return false;
        }

        var current = Totp.StepAt(clock.GetUtcNow());
        for (var step = Math.Max(current - 1, twoFactor.LastStep + 1); step <= current + 1; step++)
        {
            if (CryptographicOperations.FixedTimeEquals(
                Encoding.ASCII.GetBytes(Totp.Code(secret, step)), Encoding.ASCII.GetBytes(typed)))
            {
                twoFactor.LastStep = step;
                return true;
            }
        }

        return false;
    }

    private static bool SpendRecoveryCode(TwoFactor twoFactor, string typed)
    {
        var hash = Sessions.Hash(typed);
        if (!twoFactor.RecoveryCodeHashes.Contains(hash))
        {
            return false;
        }

        twoFactor.RecoveryCodeHashes = [.. twoFactor.RecoveryCodeHashes.Where(kept => kept != hash)];
        return true;
    }
}
