using System.Threading.RateLimiting;

namespace Zelar.Api.Common;

/// <summary>Teto de pedidos por minuto de um mesmo endereço, para as rotas abertas a quem não tem conta.</summary>
public abstract class AddressLimit(int requestsPerMinute) : IDisposable
{
    // Não é o AddRateLimiter: o limitador dele nunca é descartado, e o relógio dele segura a API inteira.
    private readonly PartitionedRateLimiter<string> _limiter = PartitionedRateLimiter.Create<string, string>(
        address => RateLimitPartition.GetFixedWindowLimiter(address, _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = requestsPerMinute,
            Window = TimeSpan.FromMinutes(1),
        }));

    public bool Allows(HttpContext http)
    {
        using var lease = _limiter.AttemptAcquire(http.Connection.RemoteIpAddress?.ToString() ?? "");
        return lease.IsAcquired;
    }

    public void Dispose()
    {
        _limiter.Dispose();
        GC.SuppressFinalize(this);
    }
}

public static class AddressLimits
{
    public static RouteHandlerBuilder LimitByAddress<TLimit>(this RouteHandlerBuilder route)
        where TLimit : AddressLimit =>
        route.AddEndpointFilter(async (context, next) =>
            context.HttpContext.RequestServices.GetRequiredService<TLimit>().Allows(context.HttpContext)
                ? await next(context)
                : Results.StatusCode(StatusCodes.Status429TooManyRequests));
}
