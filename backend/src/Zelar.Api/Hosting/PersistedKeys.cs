using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.DataProtection.KeyManagement;
using Microsoft.AspNetCore.DataProtection.Repositories;

namespace Zelar.Api.Hosting;

/// <summary>
/// As chaves que assinam o token de acesso e o link de confirmação ficam numa pasta que sobrevive à troca de
/// versão; sem ela, cada publicação encerraria todas as sessões.
/// </summary>
public static class PersistedKeys
{
    public const string Path = "DataProtection:KeysPath";

    public static void AddPersistedKeys(this IServiceCollection services)
    {
        services.AddDataProtection().SetApplicationName("Zelar");
        services.AddOptions<KeyManagementOptions>().Configure<IConfiguration, ILoggerFactory>(
            (options, configuration, loggers) =>
            {
                if (configuration[Path] is { Length: > 0 } path)
                {
                    options.XmlRepository = new FileSystemXmlRepository(new DirectoryInfo(path), loggers);
                }
            });
    }
}
