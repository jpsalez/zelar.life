using System.Buffers.Text;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.BearerToken;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Zelar.Api.Data;

namespace Zelar.Api.Modules.Auth;

/// <summary>
/// Token de acesso curto e cifrado, sem estado; token de renovação aleatório, guardado só como hash.
/// Quem altera sessões trava antes a linha do usuário, para não haver duas rotações ao mesmo tempo.
/// </summary>
public class Sessions(ZelarDbContext database, TimeProvider clock, IOptionsMonitor<BearerTokenOptions> bearer)
{
    public static readonly TimeSpan AccessLifetime = TimeSpan.FromMinutes(15);
    public static readonly TimeSpan Lifetime = TimeSpan.FromDays(30);

    public static string NewSecret() => Base64Url.EncodeToString(RandomNumberGenerator.GetBytes(32));

    public static string Hash(string secret) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(secret)));

    /// <summary>Acrescenta o token de renovação ao contexto; quem chama grava.</summary>
    public (Session Session, RefreshToken Token) Issue(User user, DateTimeOffset expiresAt)
    {
        var secret = NewSecret();
        var token = new RefreshToken { UserId = user.Id, TokenHash = Hash(secret), ExpiresAt = expiresAt };
        database.Add(token);

        var identity = new ClaimsIdentity(
            [new Claim(ClaimTypes.NameIdentifier, user.Id.ToString())], BearerTokenDefaults.AuthenticationScheme);
        var ticket = new AuthenticationTicket(
            new ClaimsPrincipal(identity),
            new AuthenticationProperties { ExpiresUtc = clock.GetUtcNow() + AccessLifetime },
            BearerTokenDefaults.AuthenticationScheme);
        var accessToken = bearer.Get(BearerTokenDefaults.AuthenticationScheme).BearerTokenProtector.Protect(ticket);

        return (new Session(accessToken, secret, UserResponse.From(user)), token);
    }

    /// <summary>Revoga o token e todos os que o substituíram.</summary>
    public async Task RevokeChainAsync(RefreshToken token, CancellationToken cancellationToken)
    {
        var now = clock.GetUtcNow();
        token.RevokedAt ??= now;
        while (token.ReplacedById is { } nextId)
        {
            token = await database.RefreshTokens.SingleAsync(next => next.Id == nextId, cancellationToken);
            token.RevokedAt ??= now;
        }
    }

    /// <summary>Encerra todas as sessões da conta; os aparelhos delas também deixam de receber avisos.</summary>
    public async Task RevokeAllAsync(Guid userId, CancellationToken cancellationToken)
    {
        var now = clock.GetUtcNow();
        await database.RefreshTokens
            .Where(token => token.UserId == userId && token.RevokedAt == null)
            .ExecuteUpdateAsync(set => set.SetProperty(token => token.RevokedAt, now), cancellationToken);
        await database.Devices.Where(device => device.UserId == userId).ExecuteDeleteAsync(cancellationToken);
    }
}

public static class CurrentUser
{
    public static Guid UserId(this ClaimsPrincipal principal) =>
        Guid.Parse(principal.FindFirstValue(ClaimTypes.NameIdentifier)!);
}
