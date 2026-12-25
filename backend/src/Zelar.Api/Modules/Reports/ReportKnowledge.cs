using System.Security.Cryptography;
using System.Text;

namespace Zelar.Api.Modules.Reports;

/// <summary>A base de conhecimento (spec 07): texto fixo, sem dado de paciente, igual a cada chamada.</summary>
public static class ReportKnowledge
{
    private static readonly string Common = Read("common.md");
    private static readonly Dictionary<ReportType, string> ByType = Enum.GetValues<ReportType>()
        .ToDictionary(type => type, type => Read($"{type.ToString().ToLowerInvariant()}.md"));

    /// <summary>Sai do conteúdo, então mudar um arquivo já muda a versão.</summary>
    public static readonly string Version = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(
        Common + string.Concat(ByType.OrderBy(entry => entry.Key).Select(entry => entry.Value)))))[..12];

    public static string For(ReportType type) => $"{Common}\n{ByType[type]}";

    public static string Read(string file)
    {
        using var stream = typeof(ReportKnowledge).Assembly.GetManifestResourceStream($"Reports.{file}")!;
        return new StreamReader(stream).ReadToEnd();
    }
}
