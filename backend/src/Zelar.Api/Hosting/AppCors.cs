using Microsoft.AspNetCore.Cors.Infrastructure;

namespace Zelar.Api.Hosting;

/// <summary>
/// O site está na mesma origem e não precisa de CORS. Só o app Android, cuja página abre em
/// <c>https://localhost</c>, chama a API de outra origem (<c>Cors:Origins</c>, separadas por vírgula).
/// </summary>
public static class AppCors
{
    private const string AndroidApp = "https://localhost";

    public static void AddAppCors(this IServiceCollection services)
    {
        services.AddCors();
        services.AddOptions<CorsOptions>().Configure<IConfiguration>((options, configuration) =>
            options.AddDefaultPolicy(policy => policy
                .WithOrigins((configuration["Cors:Origins"] is { Length: > 0 } origins ? origins : AndroidApp).Split(
                    ',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
                .AllowAnyHeader()
                .AllowAnyMethod()
                // O nome do arquivo baixado vem neste cabeçalho.
                .WithExposedHeaders("Content-Disposition")));
    }
}
