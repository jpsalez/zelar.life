using System.Security.Claims;
using System.Security.Cryptography;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using Zelar.Api.Common;
using Zelar.Api.Data;

namespace Zelar.Api.Modules.Auth;

/// <summary>
/// O link de confirmação de e-mail. Com <c>Auth:RequireConfirmedEmail</c> ligada, a conta sem e-mail confirmado
/// entra, mas não passa das rotas da própria conta.
/// </summary>
public class EmailConfirmation(IDataProtectionProvider protection, EmailQueue emails, IConfiguration configuration)
{
    public const string Required = "Auth:RequireConfirmedEmail";

    private readonly IDataProtector _protector = protection.CreateProtector("confirm-email");

    public bool IsRequired => configuration.GetValue<bool>(Required);

    public void Send(Guid userId, string address) => emails.Enqueue(new Email(
        address, "Confirme seu e-mail no Zelar",
        $"{configuration["App:WebUrl"]}/confirmar-email#token={_protector.Protect(userId.ToString())}"));

    /// <returns>De quem é o link; nulo se ele não saiu daqui.</returns>
    public Guid? Read(string token)
    {
        try
        {
            return Guid.Parse(_protector.Unprotect(token));
        }
        catch (CryptographicException)
        {
            return null;
        }
    }
}

public static class EmailConfirmationEndpoints
{
    // O endereço ainda não foi provado: os tetos protegem a caixa de entrada de um terceiro.
    private static readonly TimeSpan ResendInterval = TimeSpan.FromMinutes(1);
    private const int MaxSentPerDay = 5;

    public static void MapEmailConfirmation(this IEndpointRouteBuilder api)
    {
        api.MapPost("/auth/confirm-email", ConfirmAsync).AllowAnonymous();
        api.MapPost("/auth/confirm-email/resend", ResendAsync);
    }

    /// <summary>As rotas do grupo recusam a conta sem e-mail confirmado, se a configuração mandar.</summary>
    public static RouteGroupBuilder RequireConfirmedEmail(this RouteGroupBuilder group) =>
        group.WithMetadata(new ConfirmedEmailRequired());

    /// <summary>A exceção dentro do grupo: a emergência e o que ela precisa ler.</summary>
    public static TBuilder AllowUnconfirmedEmail<TBuilder>(this TBuilder builder)
        where TBuilder : IEndpointConventionBuilder => builder.WithMetadata(new UnconfirmedEmailAllowed());

    /// <summary>Depois da autenticação e antes da rota: a recusa não depende de o pedido estar bem formado.</summary>
    public static void UseConfirmedEmail(this WebApplication app) => app.Use(async (http, next) =>
    {
        var metadata = http.GetEndpoint()?.Metadata;
        // A rota aberta a quem não tem conta (a prévia do convite) responde igual a quem tem.
        var applies = metadata?.GetMetadata<ConfirmedEmailRequired>() is not null
            && metadata.GetMetadata<UnconfirmedEmailAllowed>() is null
            && metadata.GetMetadata<IAllowAnonymous>() is null
            && http.User.Identity is { IsAuthenticated: true }
            && http.RequestServices.GetRequiredService<EmailConfirmation>().IsRequired;
        if (applies)
        {
            var userId = http.User.UserId();
            var confirmed = await http.RequestServices.GetRequiredService<ZelarDbContext>().Users.AnyAsync(
                user => user.Id == userId && user.EmailConfirmedAt != null, http.RequestAborted);
            if (!confirmed)
            {
                throw new ApiError(403, "email_unconfirmed", "Confirme seu e-mail para continuar.");
            }
        }

        await next(http);
    });

    private static async Task<IResult> ConfirmAsync(
        ConfirmEmailRequest request, ZelarDbContext database, TimeProvider clock, EmailConfirmation confirmation,
        CancellationToken cancellationToken)
    {
        var user = confirmation.Read(request.Token) is { } userId
            ? await database.Users.FindAsync([userId], cancellationToken)
            : null;
        if (user is null)
        {
            throw new ApiError(400, "token_invalid", "Este link não é válido.");
        }

        user.EmailConfirmedAt ??= clock.GetUtcNow();
        await database.SaveChangesAsync(cancellationToken);
        return Results.NoContent();
    }

    /// <summary>
    /// Um link por minuto e cinco por dia, por conta. Responde igual tenha saído e-mail ou não (já confirmado, ou
    /// teto atingido).
    /// </summary>
    private static async Task<IResult> ResendAsync(
        ClaimsPrincipal principal, ZelarDbContext database, TimeProvider clock, EmailConfirmation confirmation,
        CancellationToken cancellationToken)
    {
        var userId = principal.UserId();
        var now = clock.GetUtcNow();
        var minuteAgo = now - ResendInterval;
        var dayAgo = now.AddDays(-1);
        // Numa instrução só: dois pedidos simultâneos mandam um e-mail. Ficam os envios das últimas 24 h.
        var claimed = await database.Database.ExecuteSqlAsync($"""
            UPDATE "Users" SET "ConfirmationsSentAt" = array_append(
                ARRAY(SELECT sent FROM unnest("ConfirmationsSentAt") AS sent WHERE sent > {dayAgo}), {now})
            WHERE "Id" = {userId} AND "EmailConfirmedAt" IS NULL
                AND NOT EXISTS (SELECT 1 FROM unnest("ConfirmationsSentAt") AS sent WHERE sent > {minuteAgo})
                AND (SELECT count(*) FROM unnest("ConfirmationsSentAt") AS sent WHERE sent > {dayAgo})
                    < {MaxSentPerDay}
            """, cancellationToken);
        if (claimed == 1)
        {
            confirmation.Send(
                userId, await database.Users.Where(user => user.Id == userId).Select(user => user.Email)
                    .SingleAsync(cancellationToken));
        }

        return Results.NoContent();
    }

    private sealed class ConfirmedEmailRequired;

    private sealed class UnconfirmedEmailAllowed;
}
