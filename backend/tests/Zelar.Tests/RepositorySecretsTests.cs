using System.Diagnostics;
using System.Text.RegularExpressions;

namespace Zelar.Tests;

public partial class RepositorySecretsTests
{
    private const long MaxSize = 1024 * 1024;

    [Fact]
    public void Nenhum_arquivo_do_repositorio_traz_segredo_de_verdade()
    {
        var root = RepositoryRoot();
        Assert.SkipWhen(root is null, "Fora de um repositório git.");

        var files = TrackedFiles(root!);
        var leaks = files
            .Where(file => new FileInfo(Path.Combine(root!, file)) is { Exists: true, Length: <= MaxSize })
            .Where(file => RealKey().IsMatch(File.ReadAllText(Path.Combine(root!, file))))
            .ToList();
        var environments = files.Where(file => EnvironmentFile().IsMatch(file)).ToList();

        Assert.NotEmpty(files);
        Assert.Empty(leaks);
        Assert.Empty(environments);
    }

    [Theory]
    // Partidos para a varredura não acusar este arquivo.
    [InlineData("sk-ant-" + "api03-AbCdEfGhIjKlMnOpQrStUvWxYz0123456789", true)]
    [InlineData("-----BEGIN OPENSSH " + "PRIVATE KEY-----", true)]
    [InlineData("AGE-SECRET-" + "KEY-1QQQQQQQQQQQQQQQQQQQQQQQQQQQQQQQQQQQQQQQQQQQQQQQQQQQQQQQQQQ", true)]
    [InlineData("AKIA" + "ABCDEFGHIJKLMNOP", true)]
    [InlineData("Password=zelar_dev", false)]
    [InlineData("ANTHROPIC_API_KEY=", false)]
    [InlineData("sk-ant-...", false)]
    public void A_varredura_reconhece_os_formatos_de_chave(string text, bool found) =>
        Assert.Equal(found, RealKey().IsMatch(text));

    // Chave do Claude, chave privada, da AWS, do Google (Firebase), do GitHub, do Slack, do SendGrid, do Twilio e
    // a chave privada das cópias (age).
    [GeneratedRegex(
        @"sk-ant-[A-Za-z0-9_-]{20,}|-----BEGIN [A-Z ]*PRIVATE KEY-----|\bAKIA[0-9A-Z]{16}\b|\bAIza[0-9A-Za-z_-]{35}\b"
        + @"|\bgh[pousr]_[A-Za-z0-9]{36}\b|\bxox[baprs]-[0-9A-Za-z-]{10,}|\bSG\.[A-Za-z0-9_-]{22}\.[A-Za-z0-9_-]{43}\b"
        + @"|\bSK[0-9a-f]{32}\b|AGE-SECRET-KEY-1[0-9A-Z]{58}")]
    private static partial Regex RealKey();

    [GeneratedRegex(@"(^|/)\.env(\.(?!example$)[^/]*)?$")]
    private static partial Regex EnvironmentFile();

    private static string? RepositoryRoot()
    {
        var folder = new DirectoryInfo(AppContext.BaseDirectory);
        while (folder is not null && !Directory.Exists(Path.Combine(folder.FullName, ".git")))
        {
            folder = folder.Parent;
        }

        return folder?.FullName;
    }

    /// <summary>Os rastreados e os novos ainda sem commit; o que o <c>.gitignore</c> tira fica de fora.</summary>
    private static List<string> TrackedFiles(string root)
    {
        using var git = Process.Start(new ProcessStartInfo(
            "git", ["-C", root, "ls-files", "-z", "--cached", "--others", "--exclude-standard"])
        {
            RedirectStandardOutput = true,
        })!;
        var output = git.StandardOutput.ReadToEnd();
        git.WaitForExit();
        return [.. output.Split('\0', StringSplitOptions.RemoveEmptyEntries)];
    }
}
