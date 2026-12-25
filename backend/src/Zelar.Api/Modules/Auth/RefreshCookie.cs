using Zelar.Api.Common;

namespace Zelar.Api.Modules.Auth;

/// <summary>
/// No site, o token de renovação vive só neste cookie, que o script da página não lê. O app Android abre em outra
/// origem e não tem como usá-lo: pede a sessão com <c>X-Refresh-Token: body</c> e manda o token no corpo.
/// </summary>
public static class RefreshCookie
{
    public const string Name = "zelar_refresh";

    /// <summary>Entrar e cadastrar: o cliente escolhe por onde o token de renovação vai.</summary>
    public static Session Deliver(this HttpContext http, Session session, DateTimeOffset expiresAt) =>
        http.Deliver(session, expiresAt, inBody: http.Request.Headers["X-Refresh-Token"] == "body");

    /// <returns>A sessão como vai na resposta: sem o token de renovação, se ele foi no cookie.</returns>
    public static Session Deliver(this HttpContext http, Session session, DateTimeOffset expiresAt, bool inBody)
    {
        // A resposta leva token: nenhum cache no caminho pode guardá-la.
        http.Response.Headers.CacheControl = "no-store";
        if (inBody)
        {
            return session;
        }

        http.Response.Cookies.Append(Name, session.RefreshToken!, Options(http, expiresAt));
        return session with { RefreshToken = null };
    }

    /// <summary>O token do cookie, aceito só em pedido feito pela página do próprio site.</summary>
    public static string? Read(HttpContext http)
    {
        if (http.Request.Cookies[Name] is not { } secret)
        {
            return null;
        }

        // SameSite=Strict já segura o pedido de outro site; a origem conferida vale para o navegador que o ignore.
        return IsFromThisSite(http.Request)
            ? secret
            : throw new ApiError(403, "forbidden", "Você não tem permissão para isso.");
    }

    public static void Delete(HttpContext http) => http.Response.Cookies.Delete(Name, Options(http, null));

    // O navegador atual diz de onde vem o pedido (o cabeçalho repetido não vale). Para os outros vale a origem,
    // que tem de ter o endereço do pedido (sem o esquema: atrás do proxy ele pode chegar por HTTP).
    private static bool IsFromThisSite(HttpRequest request)
    {
        var site = request.Headers["Sec-Fetch-Site"];
        return site.Count > 0
            ? site == "same-origin"
            : Uri.TryCreate(request.Headers.Origin, UriKind.Absolute, out var origin)
                && string.Equals(origin.Authority, request.Host.Value, StringComparison.OrdinalIgnoreCase);
    }

    private static CookieOptions Options(HttpContext http, DateTimeOffset? expiresAt) => new()
    {
        HttpOnly = true,
        // Em desenvolvimento o site abre por HTTP.
        Secure = !http.RequestServices.GetRequiredService<IHostEnvironment>().IsDevelopment(),
        SameSite = SameSiteMode.Strict,
        Path = "/api/v1/auth",
        Expires = expiresAt,
    };
}
