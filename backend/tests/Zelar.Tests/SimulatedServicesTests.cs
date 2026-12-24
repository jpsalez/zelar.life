using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Logging;

namespace Zelar.Tests;

public class SimulatedServicesTests(ApiFactory factory)
{
    [Theory]
    [InlineData("Production", "", "e-mail,push,SMS,transcrição de voz,modelo do assistente")]
    [InlineData("Production", "chave", "e-mail,push,SMS,transcrição de voz")]
    [InlineData("Development", "", "")]
    public void Fora_de_Development_cada_servico_simulado_avisa_ao_subir(
        string environment, string apiKey, string expected)
    {
        var logs = new CapturedLogs();
        using var api = factory.CreateIsolated(builder => builder
            .UseEnvironment(environment)
            .UseSetting("Ai:ApiKey", apiKey)
            .ConfigureLogging(logging => logging.AddProvider(logs)));

        using var client = api.CreateClient();

        const string Warning = "Serviço simulado em uso: ";
        Assert.Equal(
            expected.Split(',', StringSplitOptions.RemoveEmptyEntries),
            logs.Lines.Where(line => line.StartsWith(Warning)).Select(line => line[Warning.Length..].TrimEnd()));
    }
}
