using System.Net;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

namespace Zelar.Tests;

public class TrustedProxiesTests(ApiFactory factory)
{
    private const string Proxy = "10.0.0.2";

    // O link público aceita 30 pedidos por minuto de cada endereço.
    private const int Requests = 31;

    [Theory]
    [InlineData(Proxy, Proxy, HttpStatusCode.NotFound)]
    [InlineData("10.0.0.0/24", Proxy, HttpStatusCode.NotFound)]
    [InlineData(Proxy, "10.0.0.3", HttpStatusCode.TooManyRequests)]
    [InlineData(null, Proxy, HttpStatusCode.TooManyRequests)]
    public async Task X_Forwarded_For_so_vale_vindo_de_proxy_conhecido(
        string? known, string sender, HttpStatusCode last)
    {
        using var api = factory.CreateIsolated(builder => builder
            .UseSetting("Proxy:Known", known)
            .ConfigureTestServices(services => services.AddSingleton<IStartupFilter>(new ConnectionFrom(sender))));
        using var client = api.CreateClient();
        var response = new HttpResponseMessage();

        // Cada pedido diz vir de uma pessoa diferente: só conta como outra se quem repassa for o proxy.
        for (var person = 1; person <= Requests; person++)
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, "/r/chute");
            request.Headers.Add("X-Forwarded-For", $"203.0.113.{person}");
            response = await client.SendAsync(request, TestContext.Current.CancellationToken);
        }

        Assert.Equal(last, response.StatusCode);
    }

    /// <summary>O servidor de teste não tem conexão: põe o endereço de quem ligou.</summary>
    private sealed class ConnectionFrom(string address) : IStartupFilter
    {
        public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next) => app =>
        {
            app.Use((http, following) =>
            {
                http.Connection.RemoteIpAddress = IPAddress.Parse(address);
                return following(http);
            });
            next(app);
        };
    }
}
