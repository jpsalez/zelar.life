using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text;

namespace Zelar.Api.Modules.Auth;

/// <summary>Código do aplicativo autenticador (RFC 6238): HMAC-SHA1, 6 dígitos, janelas de 30 s.</summary>
public static class Totp
{
    private const string Base32Alphabet = "ABCDEFGHIJKLMNOPQRSTUVWXYZ234567";
    private const int PeriodSeconds = 30;

    // 160 bits, o tamanho da saída do SHA-1 (RFC 4226, seção 4): 32 letras em base 32, sem preenchimento.
    public static byte[] NewSecret() => RandomNumberGenerator.GetBytes(20);

    public static long StepAt(DateTimeOffset moment) => moment.ToUnixTimeSeconds() / PeriodSeconds;

    public static string Code(byte[] secret, long step)
    {
        Span<byte> counter = stackalloc byte[8];
        BinaryPrimitives.WriteInt64BigEndian(counter, step);
        Span<byte> hash = stackalloc byte[HMACSHA1.HashSizeInBytes];
        HMACSHA1.HashData(secret, counter, hash);
        var offset = hash[^1] & 0x0F;
        var number = BinaryPrimitives.ReadInt32BigEndian(hash[offset..]) & int.MaxValue;
        return (number % 1_000_000).ToString("D6");
    }

    public static string ToBase32(byte[] bytes)
    {
        var text = new StringBuilder();
        for (var bit = 0; bit < bytes.Length * 8; bit += 5)
        {
            var pair = (bytes[bit / 8] << 8) | (bit / 8 + 1 < bytes.Length ? bytes[bit / 8 + 1] : 0);
            text.Append(Base32Alphabet[(pair >> (11 - bit % 8)) & 31]);
        }

        return text.ToString();
    }

    /// <summary>O endereço que o QR leva, no formato que os aplicativos autenticadores leem.</summary>
    public static string Uri(string base32Secret, string account) =>
        $"otpauth://totp/Zelar:{System.Uri.EscapeDataString(account)}?secret={base32Secret}&issuer=Zelar";
}
