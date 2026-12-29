using Zelar.Api.Common;
using Zelar.Api.Modules.Assistant;

namespace Zelar.Api.Hosting;

/// <summary>Cada serviço de fora entra quando a configuração dele existe; sem ela, o envio é simulado.</summary>
public static class ExternalServices
{
    private static readonly TimeSpan PushTimeout = TimeSpan.FromSeconds(10);

    public static void AddExternalServices(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddEmail(configuration.GetSection("Email"));
        services.AddPush(configuration.GetSection("Push"));
        services.AddTranscriber(configuration["Transcription:Url"]);
        services.AddEmbedder(configuration["Embeddings:Url"]);
        services.AddSingleton<ISmsSender, FakeSmsSender>();
    }

    private static void AddEmail(this IServiceCollection services, IConfiguration settings)
    {
        services.Configure<EmailOptions>(settings);
        if (string.IsNullOrWhiteSpace(settings[nameof(EmailOptions.Host)]))
        {
            services.AddSingleton<IEmailSender, FakeEmailSender>();
            return;
        }

        services.AddSingleton<IEmailSender, SmtpEmailSender>();
    }

    private static void AddPush(this IServiceCollection services, IConfiguration settings)
    {
        services.Configure<WebPushOptions>(settings);
        if (string.IsNullOrWhiteSpace(settings[nameof(WebPushOptions.PrivateKey)]))
        {
            services.AddSingleton<IPushSender, FakePushSender>();
            return;
        }

        // Sem seguir redirecionamento: ele levaria o pedido para fora da lista de provedores.
        services.AddHttpClient<IPushSender, WebPushSender>(http => http.Timeout = PushTimeout)
            .ConfigurePrimaryHttpMessageHandler(() => new SocketsHttpHandler { AllowAutoRedirect = false });
    }

    private static void AddTranscriber(this IServiceCollection services, string? url)
    {
        if (string.IsNullOrWhiteSpace(url))
        {
            services.AddSingleton<ITranscriber, FakeTranscriber>();
            return;
        }

        services.AddHttpClient<ITranscriber, WhisperTranscriber>(http => http.BaseAddress = new(url));
    }

    private static void AddEmbedder(this IServiceCollection services, string? url)
    {
        if (string.IsNullOrWhiteSpace(url))
        {
            services.AddSingleton<IEmbedder, NoEmbedder>();
            return;
        }

        services.AddHttpClient<IEmbedder, GemmaEmbedder>(http => http.BaseAddress = new(url));
        services.AddHostedService<KnowledgeIndexer>();
    }
}
