using System.Net;
using Microsoft.AspNetCore.HttpOverrides;

namespace Zelar.Api.Hosting;

/// <summary>
/// Atrás do proxy, o endereço de quem pede vem em <c>X-Forwarded-For</c>, que qualquer um escreve: só vale o que
/// chega dos proxies de <c>Proxy:Known</c> (endereços ou redes, separados por vírgula) e da própria máquina.
/// </summary>
public static class TrustedProxies
{
    public static void AddTrustedProxies(this IServiceCollection services) =>
        services.AddOptions<ForwardedHeadersOptions>().Configure<IConfiguration>((options, configuration) =>
        {
            options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
            var known = configuration["Proxy:Known"]?.Split(
                ',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries) ?? [];
            foreach (var proxy in known)
            {
                if (IPAddress.TryParse(proxy, out var address))
                {
                    options.KnownProxies.Add(address);
                }
                else
                {
                    options.KnownIPNetworks.Add(System.Net.IPNetwork.Parse(proxy));
                }
            }
        });
}
