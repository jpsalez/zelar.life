using System.Security.Claims;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Zelar.Api.Common;
using Zelar.Api.Data;

namespace Zelar.Api.Modules.Auth;

/// <summary>
/// Segundo fator opcional, por código de aplicativo autenticador. Senha ou código errado conta no bloqueio de
/// entrar (<see cref="SignInLock"/>), também nas rotas de quem já entrou: a sessão roubada não fica adivinhando.
/// </summary>
public static class TwoFactorEndpoints
{
    public static void MapTwoFactor(this IEndpointRouteBuilder api)
    {
        var auth = api.MapGroup("/auth");
        auth.MapPost("/sign-in/two-factor", SignInAsync).AllowAnonymous().LimitByAddress<AuthLimit>();
        auth.MapGet("/two-factor", StatusAsync);
        auth.MapPost("/two-factor/setup", SetUpAsync);
        auth.MapPost("/two-factor/enable", EnableAsync);
        auth.MapPost("/two-factor/disable", DisableAsync);
        auth.MapPost("/two-factor/recovery-codes", RenewRecoveryCodesAsync);
    }

    /// <summary>O segundo passo de entrar. O pedido vale até dar certo uma vez ou vencer.</summary>
    private static async Task<Session> SignInAsync(
        TwoFactorSignInRequest request, HttpContext http, ZelarDbContext database, Sessions sessions,
        SignInLock signInLock, TwoFactorCodes codes, TimeProvider clock, CancellationToken cancellationToken)
    {
        await using var transaction = await database.Database.BeginTransactionAsync(cancellationToken);
        var hash = Sessions.Hash(request.Challenge);
        var userId = await database.TwoFactors.Where(entity => entity.ChallengeHash == hash)
            .Select(entity => (Guid?)entity.UserId).SingleOrDefaultAsync(cancellationToken)
            ?? throw ChallengeExpired();
        var (user, twoFactor) = await EnterAsync(database, signInLock, userId, cancellationToken);
        var now = clock.GetUtcNow();
        if (twoFactor?.EnabledAt is null || twoFactor.ChallengeHash != hash || twoFactor.ChallengeExpiresAt <= now)
        {
            throw ChallengeExpired();
        }

        if (!codes.Accept(twoFactor, request.Code))
        {
            throw await FailAsync(signInLock, transaction, user, cancellationToken);
        }

        twoFactor.ChallengeHash = null;
        twoFactor.ChallengeExpiresAt = null;
        await signInLock.ClearAsync(user.Email, cancellationToken);
        var (session, refresh) = sessions.Issue(user, now + Sessions.Lifetime);
        await database.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return http.Deliver(session, refresh.ExpiresAt);
    }

    private static async Task<TwoFactorStatus> StatusAsync(
        ClaimsPrincipal principal, ZelarDbContext database, CancellationToken cancellationToken)
    {
        var userId = principal.UserId();
        var twoFactor = await database.TwoFactors.AsNoTracking().SingleOrDefaultAsync(
            entity => entity.UserId == userId && entity.EnabledAt != null, cancellationToken);
        return new(twoFactor is not null, twoFactor?.RecoveryCodeHashes.Length ?? 0);
    }

    /// <summary>
    /// Gera o segredo, que só passa a valer com o primeiro código confirmado. Pede a senha: sem ela, quem pegasse
    /// a sessão aberta ativaria o segundo fator no próprio aplicativo e trancaria o dono do lado de fora.
    /// </summary>
    private static async Task<TwoFactorSetup> SetUpAsync(
        TwoFactorSetupRequest request, ClaimsPrincipal principal, HttpContext http, ZelarDbContext database,
        SignInLock signInLock, TwoFactorCodes codes, CancellationToken cancellationToken)
    {
        await using var transaction = await database.Database.BeginTransactionAsync(cancellationToken);
        var (user, twoFactor) = await EnterAsync(database, signInLock, principal.UserId(), cancellationToken);
        if (!PasswordMatches(user, request.Password))
        {
            throw await FailAsync(signInLock, transaction, user, cancellationToken);
        }

        if (twoFactor?.EnabledAt is not null)
        {
            throw new ApiError(409, "two_factor_enabled", "A verificação em duas etapas já está ativada.");
        }

        var secret = codes.Begin(user.Id, twoFactor);
        await database.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        http.Response.Headers.CacheControl = "no-store";
        return new(secret, Totp.Uri(secret, user.Email));
    }

    private static async Task<TwoFactorEnabled> EnableAsync(
        TwoFactorCodeRequest request, ClaimsPrincipal principal, HttpContext http, ZelarDbContext database,
        Sessions sessions, SignInLock signInLock, TwoFactorCodes codes, TimeProvider clock,
        CancellationToken cancellationToken)
    {
        await using var transaction = await database.Database.BeginTransactionAsync(cancellationToken);
        var (user, twoFactor) = await EnterAsync(database, signInLock, principal.UserId(), cancellationToken);
        if (!codes.IsPending(twoFactor))
        {
            throw new ApiError(409, "two_factor_not_pending", "Comece a ativação de novo.");
        }

        // Conta no bloqueio como as outras: a sessão roubada não adivinha o código de uma ativação pendente.
        if (!codes.Accept(twoFactor, request.Code))
        {
            throw await FailAsync(signInLock, transaction, user, cancellationToken);
        }

        var now = clock.GetUtcNow();
        twoFactor.EnabledAt = now;
        twoFactor.PendingUntil = null;
        var recoveryCodes = codes.NewRecoveryCodes(twoFactor);
        var session = await RestartSessionsAsync(
            http, database, sessions, user, "enable_two_factor", now, cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return new(session, recoveryCodes);
    }

    private static async Task<Session> DisableAsync(
        TwoFactorProofRequest request, ClaimsPrincipal principal, HttpContext http, ZelarDbContext database,
        Sessions sessions, SignInLock signInLock, TwoFactorCodes codes, TimeProvider clock,
        CancellationToken cancellationToken)
    {
        await using var transaction = await database.Database.BeginTransactionAsync(cancellationToken);
        var (user, twoFactor) = await ProveAsync(
            request, principal, database, signInLock, codes, transaction, cancellationToken);
        database.Remove(twoFactor);
        var session = await RestartSessionsAsync(
            http, database, sessions, user, "disable_two_factor", clock.GetUtcNow(), cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return session;
    }

    private static async Task<RecoveryCodes> RenewRecoveryCodesAsync(
        TwoFactorProofRequest request, ClaimsPrincipal principal, HttpContext http, ZelarDbContext database,
        SignInLock signInLock, TwoFactorCodes codes, CancellationToken cancellationToken)
    {
        await using var transaction = await database.Database.BeginTransactionAsync(cancellationToken);
        var (_, twoFactor) = await ProveAsync(
            request, principal, database, signInLock, codes, transaction, cancellationToken);
        var recoveryCodes = codes.NewRecoveryCodes(twoFactor);
        await database.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        http.Response.Headers.CacheControl = "no-store";
        return new(recoveryCodes);
    }

    /// <summary>Desativar e trocar os códigos de recuperação pedem a senha e um código que valha agora.</summary>
    private static async Task<(User User, TwoFactor TwoFactor)> ProveAsync(
        TwoFactorProofRequest request, ClaimsPrincipal principal, ZelarDbContext database, SignInLock signInLock,
        TwoFactorCodes codes, IDbContextTransaction transaction, CancellationToken cancellationToken)
    {
        var (user, twoFactor) = await EnterAsync(database, signInLock, principal.UserId(), cancellationToken);
        if (twoFactor?.EnabledAt is null)
        {
            throw new ApiError(409, "two_factor_disabled", "A verificação em duas etapas não está ativada.");
        }

        // As duas conferências sempre: a resposta não diz qual das duas errou.
        var proven = PasswordMatches(user, request.Password) & codes.Accept(twoFactor, request.Code);
        return proven ? (user, twoFactor) : throw await FailAsync(signInLock, transaction, user, cancellationToken);
    }

    /// <summary>
    /// Recusa a conta bloqueada e trava a linha do usuário, na ordem de entrar: as tentativas da mesma conta passam
    /// uma por vez, e o mesmo código não é aceito em dois pedidos simultâneos.
    /// </summary>
    private static async Task<(User User, TwoFactor? TwoFactor)> EnterAsync(
        ZelarDbContext database, SignInLock signInLock, Guid userId, CancellationToken cancellationToken)
    {
        var email = await database.Users.Where(user => user.Id == userId).Select(user => user.Email)
            .SingleOrDefaultAsync(cancellationToken) ?? throw AuthEndpoints.InvalidSession();
        await signInLock.EnterAsync(email, cancellationToken);
        var user = await AuthEndpoints.LockUserAsync(database, userId, cancellationToken);
        return (user, await database.TwoFactors.SingleOrDefaultAsync(
            entity => entity.UserId == userId, cancellationToken));
    }

    /// <returns>O erro a lançar: o do bloqueio, se esta tentativa o causou.</returns>
    private static async Task<ApiError> FailAsync(
        SignInLock signInLock, IDbContextTransaction transaction, User user, CancellationToken cancellationToken)
    {
        var locked = await signInLock.FailAsync(user.Email, cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return locked ?? new ApiError(400, "two_factor_invalid", "Senha ou código incorreto.");
    }

    /// <summary>
    /// Ativar e desativar derrubam as sessões da conta e abrem uma nova para quem pediu. A auditoria de cada
    /// paciente da pessoa registra o fato, sem conteúdo.
    /// </summary>
    private static async Task<Session> RestartSessionsAsync(
        HttpContext http, ZelarDbContext database, Sessions sessions, User user, string action, DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        var patientIds = await database.Memberships
            .Where(membership => membership.UserId == user.Id && membership.RemovedAt == null)
            .Select(membership => membership.PatientId).ToListAsync(cancellationToken);
        foreach (var patientId in patientIds)
        {
            database.AddAudit(patientId, user.Id, action, nameof(User), user.Id, now);
        }

        await sessions.RevokeAllAsync(user.Id, cancellationToken);
        var (session, refresh) = sessions.Issue(user, now + Sessions.Lifetime);
        await database.SaveChangesAsync(cancellationToken);
        return http.Deliver(session, refresh.ExpiresAt);
    }

    private static bool PasswordMatches(User user, string password) =>
        AuthEndpoints.Hasher.VerifyHashedPassword(user, user.PasswordHash, password)
            != PasswordVerificationResult.Failed;

    private static ApiError ChallengeExpired() =>
        new(401, "two_factor_expired", "O tempo para informar o código acabou. Entre de novo.");
}
