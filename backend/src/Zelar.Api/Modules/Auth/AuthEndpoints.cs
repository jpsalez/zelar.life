using System.Security.Claims;
using System.Security.Cryptography;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Zelar.Api.Common;
using Zelar.Api.Data;
using Zelar.Api.Modules.Team;

namespace Zelar.Api.Modules.Auth;

public static class AuthEndpoints
{
    private static readonly TimeSpan ResetLifetime = TimeSpan.FromHours(1);

    // Quem pede sem parar não enche a caixa de entrada de outra pessoa.
    private static readonly TimeSpan ResetInterval = TimeSpan.FromMinutes(1);
    private static readonly PasswordHasher<User> Hasher = new();

    // Verificado quando o e-mail não existe, para a resposta demorar o mesmo.
    private static readonly string UnknownUserHash = Hasher.HashPassword(null!, Sessions.NewSecret());

    public static void MapAuth(this IEndpointRouteBuilder api)
    {
        var auth = api.MapGroup("/auth");
        auth.MapPost("/sign-up", SignUpAsync).AllowAnonymous().LimitByAddress<AuthLimit>();
        auth.MapPost("/sign-in", SignInAsync).AllowAnonymous().LimitByAddress<AuthLimit>();
        auth.MapPost("/refresh", RefreshAsync).AllowAnonymous();
        auth.MapPost("/sign-out", SignOutAsync).AllowAnonymous();
        auth.MapPost("/password-reset", RequestReset).AllowAnonymous().LimitByAddress<AuthLimit>();
        auth.MapPost("/password-reset/confirm", ResetPasswordAsync).AllowAnonymous().LimitByAddress<AuthLimit>();
        auth.MapPost("/confirm-email", ConfirmEmailAsync).AllowAnonymous();
        auth.MapGet("/me", MeAsync);
    }

    private static async Task<IResult> SignUpAsync(
        SignUpRequest request, HttpContext http, ZelarDbContext database, Sessions sessions, TimeProvider clock,
        IDataProtectionProvider protection, EmailQueue emails, IConfiguration configuration,
        CancellationToken cancellationToken)
    {
        var address = Normalize(request.Email);
        if (await database.Users.AnyAsync(user => user.Email == address, cancellationToken))
        {
            throw EmailTaken();
        }

        var now = clock.GetUtcNow();
        var user = new User
        {
            Name = request.Name.Trim(),
            Email = address,
            Phone = new string([.. request.Phone.Where(char.IsAsciiDigit)]),
            TermsAcceptedAt = now,
            CreatedAt = now,
        };
        user.PasswordHash = Hasher.HashPassword(user, request.Password);
        // Convite recusado desfaz a conta: ou entram os dois, ou nenhum.
        await using var transaction = await database.Database.BeginTransactionAsync(cancellationToken);
        database.Add(user);
        var (session, refresh) = sessions.Issue(user, now + Sessions.Lifetime);
        try
        {
            await database.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException exception)
            when (exception.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            throw EmailTaken();
        }

        if (request.InviteCode is { } inviteCode)
        {
            await InvitationEndpoints.JoinAsync(database, user.Id, inviteCode, now, cancellationToken);
        }

        await transaction.CommitAsync(cancellationToken);
        var token = ConfirmationProtector(protection).Protect(user.Id.ToString());
        emails.Enqueue(new Email(
            user.Email, "Confirme seu e-mail no Zelar",
            $"{configuration["App:WebUrl"]}/confirmar-email#token={token}"));
        return Results.Json(
            http.Deliver(session, refresh.ExpiresAt),
            statusCode: StatusCodes.Status201Created);
    }

    private static async Task<Session> SignInAsync(
        SignInRequest request, HttpContext http, ZelarDbContext database, Sessions sessions, SignInLock signInLock,
        TimeProvider clock, CancellationToken cancellationToken)
    {
        await using var transaction = await database.Database.BeginTransactionAsync(cancellationToken);
        var address = Normalize(request.Email);
        await signInLock.EnterAsync(address, cancellationToken);
        var user = (await database.Users
            .FromSql($"""SELECT * FROM "Users" WHERE "Email" = {address} FOR NO KEY UPDATE""")
            .ToListAsync(cancellationToken)).SingleOrDefault();
        var result = Hasher.VerifyHashedPassword(user!, user?.PasswordHash ?? UnknownUserHash, request.Password);
        if (user is null || result == PasswordVerificationResult.Failed)
        {
            var locked = await signInLock.FailAsync(address, cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            throw locked ?? WrongCredentials();
        }

        if (result == PasswordVerificationResult.SuccessRehashNeeded)
        {
            user.PasswordHash = Hasher.HashPassword(user, request.Password);
        }

        await signInLock.ClearAsync(address, cancellationToken);
        var (session, refresh) = sessions.Issue(user, clock.GetUtcNow() + Sessions.Lifetime);
        await database.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return http.Deliver(session, refresh.ExpiresAt);
    }

    /// <summary>Quem manda o token no corpo recebe o novo no corpo; o do cookie volta só no cookie.</summary>
    private static async Task<Session> RefreshAsync(
        RefreshTokenRequest? request, HttpContext http, ZelarDbContext database, Sessions sessions,
        TimeProvider clock, CancellationToken cancellationToken)
    {
        var secret = request?.RefreshToken ?? RefreshCookie.Read(http) ?? throw InvalidSession();
        await using var transaction = await database.Database.BeginTransactionAsync(cancellationToken);
        var (user, current) = await LockSessionAsync(database, secret, cancellationToken) ?? throw InvalidSession();
        var now = clock.GetUtcNow();
        if (current.RevokedAt is not null)
        {
            // Token já trocado apresentado de novo: alguém ficou com uma cópia.
            await sessions.RevokeChainAsync(current, cancellationToken);
            await database.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            throw InvalidSession();
        }

        if (current.ExpiresAt <= now)
        {
            throw InvalidSession();
        }

        // A sessão dura 30 dias a partir do login: renovar não estende.
        var (session, next) = sessions.Issue(user, current.ExpiresAt);
        current.RevokedAt = now;
        current.ReplacedById = next.Id;
        await database.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return http.Deliver(session, next.ExpiresAt, inBody: request is not null);
    }

    /// <summary>
    /// Sem token de acesso: quem sai sem rede só alcança o servidor depois, já sem ele. Ter o token de renovação
    /// basta para encerrá-lo.
    /// </summary>
    private static async Task<IResult> SignOutAsync(
        RefreshTokenRequest? request, HttpContext http, ZelarDbContext database, Sessions sessions,
        CancellationToken cancellationToken)
    {
        var secret = request?.RefreshToken ?? RefreshCookie.Read(http);
        if (request is null)
        {
            RefreshCookie.Delete(http);
        }

        if (secret is null)
        {
            return Results.NoContent();
        }

        await using var transaction = await database.Database.BeginTransactionAsync(cancellationToken);
        if (await LockSessionAsync(database, secret, cancellationToken) is (_, var token))
        {
            await sessions.RevokeChainAsync(token, cancellationToken);
            await database.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        }

        return Results.NoContent();
    }

    /// <summary>
    /// Responde antes de procurar a conta: a busca, a gravação e o envio ficam para a fila, e a demora da resposta
    /// não diz se a conta existe.
    /// </summary>
    private static IResult RequestReset(
        PasswordResetRequest request, IEmailSender sender, EmailQueue emails, IHostEnvironment environment)
    {
        // Publicado sem fornecedor de e-mail, o link iria só para o log: melhor dizer que não dá.
        if (sender is FakeEmailSender && !environment.IsDevelopment())
        {
            throw new ApiError(503, "email_unavailable", "A recuperação de senha está indisponível no momento.");
        }

        var address = Normalize(request.Email);
        emails.Enqueue((services, cancellationToken) => CreateResetAsync(services, address, cancellationToken));
        return Results.Accepted();
    }

    /// <returns>Nulo se a conta não existe ou se já saiu um link para ela neste minuto.</returns>
    private static async Task<Email?> CreateResetAsync(
        IServiceProvider services, string address, CancellationToken cancellationToken)
    {
        var database = services.GetRequiredService<ZelarDbContext>();
        var now = services.GetRequiredService<TimeProvider>().GetUtcNow();
        var userId = await database.Users.Where(user => user.Email == address)
            .Select(user => (Guid?)user.Id).SingleOrDefaultAsync(cancellationToken);
        var latest = now + ResetLifetime - ResetInterval;
        if (userId is not { } id || await database.PasswordResets.AnyAsync(
            reset => reset.UserId == id && reset.ExpiresAt > latest, cancellationToken))
        {
            return null;
        }

        var secret = Sessions.NewSecret();
        database.Add(new PasswordReset
        {
            UserId = id,
            TokenHash = Sessions.Hash(secret),
            ExpiresAt = now + ResetLifetime,
        });
        await database.SaveChangesAsync(cancellationToken);
        var site = services.GetRequiredService<IConfiguration>()["App:WebUrl"];
        return new(address, "Nova senha no Zelar", $"{site}/nova-senha#token={secret}");
    }

    private static async Task<IResult> ResetPasswordAsync(
        NewPasswordRequest request, ZelarDbContext database, SignInLock signInLock, TimeProvider clock,
        CancellationToken cancellationToken)
    {
        await using var transaction = await database.Database.BeginTransactionAsync(cancellationToken);
        var hash = Sessions.Hash(request.Token);
        var userId = await database.PasswordResets
            .Where(reset => reset.TokenHash == hash)
            .Select(reset => (Guid?)reset.UserId)
            .SingleOrDefaultAsync(cancellationToken)
            ?? throw InvalidReset();
        var user = await LockUserAsync(database, userId, cancellationToken);
        var now = clock.GetUtcNow();
        var usable = await database.PasswordResets.AnyAsync(
            reset => reset.TokenHash == hash && reset.UsedAt == null && reset.ExpiresAt > now, cancellationToken);
        if (!usable)
        {
            throw InvalidReset();
        }

        user.PasswordHash = Hasher.HashPassword(user, request.Password);
        user.EmailConfirmedAt ??= now;
        await database.SaveChangesAsync(cancellationToken);
        await signInLock.ClearAsync(user.Email, cancellationToken);
        // Os outros links pendentes também deixam de valer.
        await database.PasswordResets
            .Where(reset => reset.UserId == userId && reset.UsedAt == null)
            .ExecuteUpdateAsync(set => set.SetProperty(reset => reset.UsedAt, now), cancellationToken);
        await database.RefreshTokens
            .Where(token => token.UserId == userId && token.RevokedAt == null)
            .ExecuteUpdateAsync(set => set.SetProperty(token => token.RevokedAt, now), cancellationToken);
        // As sessões caíram: os aparelhos delas também deixam de receber avisos.
        await database.Devices.Where(device => device.UserId == userId).ExecuteDeleteAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return Results.NoContent();
    }

    private static async Task<IResult> ConfirmEmailAsync(
        ConfirmEmailRequest request, ZelarDbContext database, TimeProvider clock, IDataProtectionProvider protection,
        CancellationToken cancellationToken)
    {
        Guid userId;
        try
        {
            userId = Guid.Parse(ConfirmationProtector(protection).Unprotect(request.Token));
        }
        catch (CryptographicException)
        {
            throw InvalidConfirmation();
        }

        var user = await database.Users.FindAsync([userId], cancellationToken) ?? throw InvalidConfirmation();
        user.EmailConfirmedAt ??= clock.GetUtcNow();
        await database.SaveChangesAsync(cancellationToken);
        return Results.NoContent();
    }

    private static async Task<UserResponse> MeAsync(
        ClaimsPrincipal principal, ZelarDbContext database, CancellationToken cancellationToken)
    {
        var user = await database.Users.FindAsync([principal.UserId()], cancellationToken) ?? throw InvalidSession();
        return UserResponse.From(user);
    }

    /// <returns>O dono do token de renovação, com a linha travada, e o token; nulo se o token não existe.</returns>
    private static async Task<(User User, RefreshToken Token)?> LockSessionAsync(
        ZelarDbContext database, string secret, CancellationToken cancellationToken)
    {
        var hash = Sessions.Hash(secret);
        var userId = await database.RefreshTokens
            .Where(token => token.TokenHash == hash)
            .Select(token => (Guid?)token.UserId)
            .SingleOrDefaultAsync(cancellationToken);
        if (userId is not { } id)
        {
            return null;
        }

        var user = await LockUserAsync(database, id, cancellationToken);
        return (user, await database.RefreshTokens.SingleAsync(token => token.TokenHash == hash, cancellationToken));
    }

    private static async Task<User> LockUserAsync(
        ZelarDbContext database, Guid userId, CancellationToken cancellationToken) =>
        (await database.Users
            .FromSql($"""SELECT * FROM "Users" WHERE "Id" = {userId} FOR NO KEY UPDATE""")
            .ToListAsync(cancellationToken)).Single();

    private static IDataProtector ConfirmationProtector(IDataProtectionProvider protection) =>
        protection.CreateProtector("confirm-email");

    private static string Normalize(string email) => email.Trim().ToLowerInvariant();

    private static ApiError EmailTaken() =>
        new(409, "email_taken", "Já existe uma conta com esse e-mail. Entre com a sua senha.");

    private static ApiError WrongCredentials() => new(401, "unauthenticated", "E-mail ou senha incorretos.");

    private static ApiError InvalidSession() => new(401, "unauthenticated", "Entre novamente para continuar.");

    private static ApiError InvalidReset() =>
        new(400, "reset_invalid", "Este link não vale mais. Peça um novo.");

    private static ApiError InvalidConfirmation() => new(400, "token_invalid", "Este link não é válido.");
}

/// <summary>Cadastro, login e nova senha: o bloqueio por conta não segura quem troca de e-mail a cada tentativa.</summary>
public sealed class AuthLimit(IConfiguration configuration)
    : AddressLimit(configuration.GetValue("Auth:RequestsPerMinute", 20));
