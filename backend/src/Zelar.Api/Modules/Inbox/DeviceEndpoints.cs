using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Zelar.Api.Common;
using Zelar.Api.Data;
using Zelar.Api.Modules.Auth;

namespace Zelar.Api.Modules.Inbox;

public record RegisterDeviceRequest(
    [Required(ErrorMessage = "Informe o token do aparelho.")]
    [StringLength(2048, ErrorMessage = "Token inválido.")]
    [RegularExpression(@"^[^/\s]+$", ErrorMessage = "Token inválido.")]
    string PushToken,
    [AllowedValues(Device.Android, Device.Web, ErrorMessage = "Aparelho desconhecido.")]
    string Platform,
    [Required(ErrorMessage = "Informe a versão do app.")]
    [StringLength(30, ErrorMessage = "Use até 30 caracteres.")]
    string AppVersion);

/// <summary>Nulo quando o servidor não está configurado para enviar.</summary>
public record PushKeyResponse(string? PublicKey);

public static class DeviceEndpoints
{
    // Cada aparelho multiplica os envios de cada aviso e atrasa a fila de todos.
    private const int MaxDevicesPerAccount = 10;

    public static void MapDevices(this IEndpointRouteBuilder api)
    {
        api.MapGet("/devices/key", (IOptions<WebPushOptions> options) => new PushKeyResponse(options.Value.PublicKey));
        api.MapPut("/devices", RegisterAsync);
        api.MapDelete("/devices/{pushToken}", RemoveAsync);
    }

    /// <summary>
    /// O token é do aparelho: quem entra nele o leva. Num comando só, para dois registros juntos não se chocarem.
    /// </summary>
    private static async Task<IResult> RegisterAsync(
        RegisterDeviceRequest request, ClaimsPrincipal principal, ZelarDbContext database, TimeProvider clock,
        CancellationToken cancellationToken)
    {
        if (request.Platform == Device.Web && WebPushSubscription.Parse(request.PushToken) is null)
        {
            throw new ApiError(400, "validation", "Este navegador não é aceito para notificações.");
        }

        var userId = principal.UserId();
        await database.Database.ExecuteSqlAsync(
            $"""
            INSERT INTO "Devices" ("Id", "UserId", "PushToken", "Platform", "AppVersion", "LastSeenAt")
            VALUES ({Guid.CreateVersion7()}, {userId}, {request.PushToken}, {request.Platform},
                {request.AppVersion}, {clock.GetUtcNow()})
            ON CONFLICT ("PushToken") DO UPDATE SET "UserId" = EXCLUDED."UserId",
                "AppVersion" = EXCLUDED."AppVersion", "LastSeenAt" = EXCLUDED."LastSeenAt", "RevokedAt" = NULL
            """,
            cancellationToken);
        await database.Devices
            .Where(device => device.UserId == userId)
            .OrderByDescending(device => device.LastSeenAt).ThenByDescending(device => device.Id)
            .Skip(MaxDevicesPerAccount)
            .ExecuteDeleteAsync(cancellationToken);
        return Results.NoContent();
    }

    /// <summary>Ao sair da conta. O token de outra pessoa fica como está.</summary>
    private static async Task<IResult> RemoveAsync(
        string pushToken, ClaimsPrincipal principal, ZelarDbContext database, CancellationToken cancellationToken)
    {
        var userId = principal.UserId();
        await database.Devices
            .Where(device => device.PushToken == pushToken && device.UserId == userId)
            .ExecuteDeleteAsync(cancellationToken);
        return Results.NoContent();
    }
}
