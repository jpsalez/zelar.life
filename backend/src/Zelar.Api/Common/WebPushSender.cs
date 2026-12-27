using System.Buffers.Text;
using System.Net;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.Extensions.Options;
using Zelar.Api.Modules.Inbox;

namespace Zelar.Api.Common;

/// <summary>O par VAPID do servidor, em base64url. Sem ele, o envio é simulado.</summary>
public class WebPushOptions
{
    public string? PublicKey { get; set; }
    public string? PrivateKey { get; set; }

    /// <summary>"mailto:..." ou o endereço do site, para o provedor falar com quem envia.</summary>
    public string? Subject { get; set; }
}

/// <summary>A inscrição do navegador, que o aparelho manda como token (JSON em base64url).</summary>
public record WebPushSubscription(string Endpoint, string P256dh, string Auth)
{
    // O endereço vem do aparelho: sem esta lista, o servidor chamaria qualquer um.
    private static readonly string[] Providers =
        ["fcm.googleapis.com", ".push.services.mozilla.com", ".notify.windows.com", ".push.apple.com"];

    /// <returns>Nulo se não é uma inscrição de um provedor conhecido.</returns>
    public static WebPushSubscription? Parse(string token)
    {
        try
        {
            var subscription = JsonSerializer.Deserialize<WebPushSubscription>(
                Base64Url.DecodeFromChars(token), ApiJson.Options);
            return subscription is { Endpoint: not null, P256dh: not null, Auth: not null }
                && Uri.TryCreate(subscription.Endpoint, UriKind.Absolute, out var endpoint)
                && endpoint is { Scheme: "https", IsDefaultPort: true } && IsKnown(endpoint.Host)
                    ? subscription
                    : null;
        }
        catch (Exception exception) when (exception is FormatException or JsonException)
        {
            return null;
        }
    }

    private static bool IsKnown(string host) => Providers.Any(provider =>
        provider.StartsWith('.') ? host.EndsWith(provider, StringComparison.Ordinal) : host == provider);
}

/// <summary>Notificação com o app fechado, direto ao provedor do navegador (Web Push com VAPID).</summary>
public class WebPushSender(HttpClient http, IOptions<WebPushOptions> options, TimeProvider clock) : IPushSender
{
    private static readonly TimeSpan TokenLifetime = TimeSpan.FromHours(12);
    // Um aviso de ontem já não serve; a emergência também não toca horas depois.
    private const string TimeToLiveSeconds = "3600";

    public async Task<PushResult> SendAsync(PushMessage message, CancellationToken cancellationToken)
    {
        // O navegador exige mostrar algo a cada envio: o aviso silencioso é só do app nativo.
        if (message.Title is null)
        {
            return PushResult.Sent;
        }

        if (WebPushSubscription.Parse(message.PushToken) is not { } subscription)
        {
            return PushResult.InvalidToken;
        }

        using var request = Request(message, subscription);
        using var response = await http.SendAsync(request, cancellationToken);
        if (response.StatusCode is HttpStatusCode.NotFound or HttpStatusCode.Gone)
        {
            return PushResult.InvalidToken;
        }

        response.EnsureSuccessStatusCode();
        return PushResult.Sent;
    }

    private HttpRequestMessage Request(PushMessage message, WebPushSubscription subscription)
    {
        var payload = JsonSerializer.SerializeToUtf8Bytes(
            new { message.Title, message.Alarm, message.Link, message.Tag, message.PatientId }, ApiJson.Options);
        using var ephemeral = ECDiffieHellman.Create(ECCurve.NamedCurves.nistP256);
        var body = WebPushEncryption.Encrypt(
            payload, Base64Url.DecodeFromChars(subscription.P256dh), Base64Url.DecodeFromChars(subscription.Auth),
            ephemeral, RandomNumberGenerator.GetBytes(16));
        var content = new ByteArrayContent(body);
        content.Headers.ContentType = new("application/octet-stream");
        content.Headers.ContentEncoding.Add("aes128gcm");
        var endpoint = new Uri(subscription.Endpoint);
        var request = new HttpRequestMessage(HttpMethod.Post, endpoint) { Content = content };
        request.Headers.Add("TTL", TimeToLiveSeconds);
        request.Headers.Add("Urgency", message.Alarm ? "high" : "normal");
        request.Headers.Authorization = new AuthenticationHeaderValue(
            "vapid", $"t={Token(endpoint)}, k={options.Value.PublicKey}");
        return request;
    }

    /// <summary>O JWT que prova ao provedor que quem envia é o dono da chave que o navegador inscreveu.</summary>
    private string Token(Uri endpoint)
    {
        var claims = new
        {
            aud = endpoint.GetLeftPart(UriPartial.Authority),
            exp = (clock.GetUtcNow() + TokenLifetime).ToUnixTimeSeconds(),
            sub = options.Value.Subject,
        };
        var unsigned = $"{Encode(new { typ = "JWT", alg = "ES256" })}.{Encode(claims)}";
        using var key = ECDsa.Create(WebPushEncryption.Point(
            Base64Url.DecodeFromChars(options.Value.PublicKey), Base64Url.DecodeFromChars(options.Value.PrivateKey)));
        var signature = key.SignData(System.Text.Encoding.ASCII.GetBytes(unsigned), HashAlgorithmName.SHA256);
        return $"{unsigned}.{Base64Url.EncodeToString(signature)}";
    }

    private static string Encode(object part) =>
        Base64Url.EncodeToString(JsonSerializer.SerializeToUtf8Bytes(part));
}
