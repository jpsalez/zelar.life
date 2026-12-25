using Microsoft.Extensions.Options;
using Zelar.Api.Modules.Assistant;

namespace Zelar.Api.Common;

public static class SimulatedServices
{
    /// <summary>
    /// Fora de Development, cada serviço ainda simulado é avisado ao subir. E-mail e SMS como erro: sem eles a
    /// nova senha não chega (a rota responde indisponível) e a emergência sem resposta não alcança ninguém.
    /// </summary>
    public static void WarnAboutSimulatedServices(this WebApplication app)
    {
        if (app.Environment.IsDevelopment())
        {
            return;
        }

        var services = app.Services;
        (string Name, bool Simulated, LogLevel Level)[] externals =
        [
            ("e-mail", services.GetRequiredService<IEmailSender>() is FakeEmailSender, LogLevel.Error),
            ("push", services.GetRequiredService<IPushSender>() is FakePushSender, LogLevel.Warning),
            ("SMS", services.GetRequiredService<ISmsSender>() is FakeSmsSender, LogLevel.Error),
            ("transcrição de voz", services.GetRequiredService<ITranscriber>() is FakeTranscriber, LogLevel.Warning),
            ("modelo do assistente",
                string.IsNullOrWhiteSpace(services.GetRequiredService<IOptions<AiOptions>>().Value.ApiKey),
                LogLevel.Warning),
        ];
        foreach (var (name, _, level) in externals.Where(external => external.Simulated))
        {
            app.Logger.Log(level, "Serviço simulado em uso: {Service}", name);
        }
    }
}
