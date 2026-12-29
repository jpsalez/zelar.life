using Microsoft.AspNetCore.StaticFiles;

namespace Zelar.Api.Hosting;

/// <summary>O front compilado, em <c>wwwroot</c>, servido na mesma origem da API.</summary>
public static class StaticSite
{
    // Sem script nem estilo embutido; a fonte vem do Google e o `blob:` é de imagem e áudio baixados pelo cliente da API.
    private const string ContentSecurityPolicy =
        "default-src 'self'; style-src 'self' https://fonts.googleapis.com; font-src https://fonts.gstatic.com; "
        + "img-src 'self' blob:; media-src blob:; object-src 'none'; base-uri 'self'; form-action 'self'; "
        + "frame-ancestors 'none'";

    private const string Index = "index.html";
    // Liga o site ao app Android. O servidor de arquivos esconde pastas que começam com ponto.
    private const string AssetLinks = "/assetlinks.json";
    private static readonly PathString[] ServerPaths = ["/api", "/r", "/health"];

    /// <summary>As rotas do app abrem o <c>index.html</c>; as do servidor que não existem seguem 404.</summary>
    public static void UseStaticSite(this WebApplication app)
    {
        app.Use((http, next) =>
        {
            if (IsPage(http.Request) && app.Environment.WebRootFileProvider.GetFileInfo(Index).Exists)
            {
                http.Request.Path = $"/{Index}";
            }
            else if (http.Request.Path == $"/.well-known{AssetLinks}")
            {
                http.Request.Path = AssetLinks;
            }

            return next(http);
        });
        var contentTypes = new FileExtensionContentTypeProvider();
        contentTypes.Mappings[".apk"] = "application/vnd.android.package-archive";
        app.UseStaticFiles(new StaticFileOptions
        {
            ContentTypeProvider = contentTypes,
            OnPrepareResponse = file => Prepare(
                file.Context.Response,
                // O Vite põe o hash do conteúdo no nome do que fica em `assets`: nunca muda sob o mesmo endereço.
                file.Context.Request.Path.StartsWithSegments("/assets")
                    ? "public, max-age=31536000, immutable"
                    : "no-cache"),
        });
    }

    private static bool IsPage(HttpRequest request) =>
        (HttpMethods.IsGet(request.Method) || HttpMethods.IsHead(request.Method))
        && !ServerPaths.Any(path => request.Path.StartsWithSegments(path))
        && !Path.HasExtension(request.Path.Value);

    private static void Prepare(HttpResponse response, string cacheControl)
    {
        var headers = response.Headers;
        headers.CacheControl = cacheControl;
        headers.ContentSecurityPolicy = ContentSecurityPolicy;
        headers.XContentTypeOptions = "nosniff";
        headers.XFrameOptions = "DENY";
        headers["Referrer-Policy"] = "strict-origin-when-cross-origin";
    }
}
