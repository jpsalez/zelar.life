using System.Buffers;
using System.Buffers.Text;
using System.Security.Cryptography;
using System.Text;

namespace Zelar.Api.Modules.Reports;

/// <summary>
/// O token é o id do link seguido do HMAC dele: a URL se remonta para "Copiar link", nada dele é guardado e o
/// banco vazado, sem a chave, não abre relatório nenhum.
/// </summary>
public class ReportLinkTokens(IConfiguration configuration, IHostEnvironment environment)
{
    private const int MinKeyLength = 32;
    private const string DevelopmentKeyPrefix = "somente-para-desenvolvimento";
    private const string DevelopmentWebUrl = "http://localhost:5173";
    private const int IdLength = 16;

    // Base64url do id e do HMAC-SHA256 (48 bytes), sem preenchimento.
    private const int TokenLength = 64;

    private static readonly SearchValues<char> Alphabet =
        SearchValues.Create("ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789-_");

    private readonly byte[] _key = ReadKey(configuration["Reports:LinkKey"], environment);
    private readonly string _webUrl = ReadWebUrl(configuration["App:WebUrl"], environment);

    private static byte[] ReadKey(string? key, IHostEnvironment environment)
    {
        if (key is not { Length: >= MinKeyLength })
        {
            throw new InvalidOperationException($"Configure Reports:LinkKey com {MinKeyLength} caracteres ou mais.");
        }

        // A de desenvolvimento está no repositório: quem o lê abriria qualquer link.
        return environment.IsDevelopment() || !key.StartsWith(DevelopmentKeyPrefix, StringComparison.Ordinal)
            ? Encoding.UTF8.GetBytes(key)
            : throw new InvalidOperationException(
                "Reports:LinkKey é a chave de desenvolvimento. Configure uma própria, secreta.");
    }

    private static string ReadWebUrl(string? url, IHostEnvironment environment)
    {
        if (!string.IsNullOrWhiteSpace(url))
        {
            return url.TrimEnd('/');
        }

        return environment.IsDevelopment()
            ? DevelopmentWebUrl
            : throw new InvalidOperationException("Configure App:WebUrl com o endereço público do site.");
    }

    public string Url(Guid linkId) => $"{_webUrl}/r/{Create(linkId)}";

    /// <returns>Nulo se o token não foi feito por este servidor.</returns>
    public Guid? Read(string token)
    {
        // Só a forma exata: o decodificador aceitaria espaços e quebras, e o link teria várias URLs.
        if (token.Length != TokenLength || token.AsSpan().ContainsAnyExcept(Alphabet))
        {
            return null;
        }

        var bytes = Base64Url.DecodeFromChars(token);
        var linkId = new Guid(bytes.AsSpan(0, IdLength));
        return CryptographicOperations.FixedTimeEquals(bytes.AsSpan(IdLength), Sign(linkId)) ? linkId : null;
    }

    private string Create(Guid linkId) => Base64Url.EncodeToString([.. linkId.ToByteArray(), .. Sign(linkId)]);

    private byte[] Sign(Guid linkId) => HMACSHA256.HashData(_key, linkId.ToByteArray());
}
