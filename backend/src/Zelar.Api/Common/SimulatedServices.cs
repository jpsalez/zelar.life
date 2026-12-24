using Microsoft.Extensions.Options;
using Zelar.Api.Modules.Assistant;

namespace Zelar.Api.Common;

public static class SimulatedServices
{
    /// <summary>Fora de Development, cada serviço ainda simulado é avisado ao subir.</summary>
    public static void WarnAboutSimulatedServices(this WebApplication app)
    {
        if (app.Environment.IsDevelopment())
        {
            return;
        }

        var services = app.Services;
        (string Name, bool Simulated)[] externals =
        [
            ("e-mail", services.GetRequiredService<IEmailSender>() is FakeEmailSender),
            ("push", services.GetRequiredService<IPushSender>() is FakePushSender),
            ("SMS", services.GetRequiredService<ISmsSender>() is FakeSmsSender),
            ("transcrição de voz", services.GetRequiredService<ITranscriber>() is FakeTranscriber),
            ("modelo do assistente",
                string.IsNullOrWhiteSpace(services.GetRequiredService<IOptions<AiOptions>>().Value.ApiKey)),
        ];
        foreach (var (name, _) in externals.Where(external => external.Simulated))
        {
            app.Logger.LogWarning("Serviço simulado em uso: {Service}", name);
        }
    }
}
