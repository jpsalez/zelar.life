using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Zelar.Api.Common;
using Zelar.Api.Data;

namespace Zelar.Api.Modules.Auth;

/// <summary>
/// Bloqueio por senhas erradas seguidas, contado pelo e-mail digitado e não pela conta: o e-mail sem cadastro
/// bloqueia igual, e quem tenta não descobre por aí se a conta existe.
/// </summary>
public class SignInLock(ZelarDbContext database, TimeProvider clock, IConfiguration configuration)
{
    private readonly int _maxFailures = configuration.GetValue("Auth:MaxFailedSignIns", 5);
    private readonly int _lockMinutes = configuration.GetValue("Auth:SignInLockMinutes", 15);

    // Derivada da chave dos links, sem a qual a API não sobe: quem só tem o banco não consegue conferir um e-mail
    // contra a tabela.
    private readonly byte[] _key = HKDF.DeriveKey(
        HashAlgorithmName.SHA256, Encoding.UTF8.GetBytes(configuration["Reports:LinkKey"]!), 32,
        info: "sign-in-failures"u8.ToArray());

    /// <summary>
    /// Recusa o e-mail bloqueado. As tentativas do mesmo e-mail passam uma por vez, até o fim da transação: em
    /// paralelo, todas veriam a contagem antiga.
    /// </summary>
    public async Task EnterAsync(string email, CancellationToken cancellationToken)
    {
        var hash = Hash(email);
        await database.Database.ExecuteSqlAsync(
            $"SELECT pg_advisory_xact_lock(hashtextextended({hash}, 0))", cancellationToken);
        var now = clock.GetUtcNow();
        if (await database.SignInFailures.AnyAsync(
            failure => failure.EmailHash == hash && failure.Count >= _maxFailures && failure.ExpiresAt > now,
            cancellationToken))
        {
            throw TooManyAttempts();
        }
    }

    /// <summary>Conta a senha errada; a contagem parada pelo tempo do bloqueio recomeça.</summary>
    /// <returns>O erro do bloqueio, se esta tentativa o causou.</returns>
    public async Task<ApiError?> FailAsync(string email, CancellationToken cancellationToken)
    {
        var now = clock.GetUtcNow();
        var count = (await database.Database.SqlQuery<int>($"""
            INSERT INTO "SignInFailures" AS failure ("EmailHash", "Count", "ExpiresAt")
            VALUES ({Hash(email)}, 1, {now.AddMinutes(_lockMinutes)})
            ON CONFLICT ("EmailHash") DO UPDATE SET
                "Count" = CASE WHEN failure."ExpiresAt" > {now} THEN failure."Count" + 1 ELSE 1 END,
                "ExpiresAt" = EXCLUDED."ExpiresAt"
            RETURNING "Count" AS "Value"
            """).ToListAsync(cancellationToken)).Single();
        return count >= _maxFailures ? TooManyAttempts() : null;
    }

    public Task ClearAsync(string email, CancellationToken cancellationToken)
    {
        var hash = Hash(email);
        return database.SignInFailures.Where(failure => failure.EmailHash == hash)
            .ExecuteDeleteAsync(cancellationToken);
    }

    public static Task PurgeAsync(ZelarDbContext database, DateTimeOffset now, CancellationToken cancellationToken) =>
        database.SignInFailures.Where(failure => failure.ExpiresAt <= now).ExecuteDeleteAsync(cancellationToken);

    private string Hash(string email) => Convert.ToHexString(HMACSHA256.HashData(_key, Encoding.UTF8.GetBytes(email)));

    private ApiError TooManyAttempts() =>
        new(429, "too_many_attempts", $"Muitas tentativas. Tente de novo em {_lockMinutes} min.");
}
