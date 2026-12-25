using System.Text;
using Zelar.Api.Modules.Auth;

namespace Zelar.Tests;

public class TotpTests
{
    // RFC 6238, apêndice B (SHA-1): os seis últimos dígitos dos códigos de oito.
    [Theory]
    [InlineData(59L, "287082")]
    [InlineData(1111111109L, "081804")]
    [InlineData(1111111111L, "050471")]
    [InlineData(1234567890L, "005924")]
    [InlineData(2000000000L, "279037")]
    [InlineData(20000000000L, "353130")]
    public void Code_matches_the_test_vectors_of_RFC_6238(long unixSeconds, string expected)
    {
        var secret = Encoding.ASCII.GetBytes("12345678901234567890");

        var code = Totp.Code(secret, Totp.StepAt(DateTimeOffset.FromUnixTimeSeconds(unixSeconds)));

        Assert.Equal(expected, code);
    }

    // RFC 4648, seção 10.
    [Theory]
    [InlineData("f", "MY")]
    [InlineData("fo", "MZXQ")]
    [InlineData("foo", "MZXW6")]
    [InlineData("foob", "MZXW6YQ")]
    [InlineData("fooba", "MZXW6YTB")]
    [InlineData("foobar", "MZXW6YTBOI")]
    public void Base32_matches_the_test_vectors_of_RFC_4648(string text, string expected) =>
        Assert.Equal(expected, Totp.ToBase32(Encoding.ASCII.GetBytes(text)));

    [Fact]
    public void Secret_has_160_bits_and_the_uri_names_the_account()
    {
        var secret = Totp.ToBase32(Totp.NewSecret());

        Assert.Equal(32, secret.Length);
        Assert.Equal(
            $"otpauth://totp/Zelar:ana%40exemplo.com?secret={secret}&issuer=Zelar",
            Totp.Uri(secret, "ana@exemplo.com"));
    }
}
