using System.Buffers.Text;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Zelar.Api.Common;

namespace Zelar.Tests;

public class WebPushTests
{
    /// <summary>O exemplo do apêndice A da RFC 8291.</summary>
    [Fact]
    public void Cifra_igual_ao_exemplo_da_norma()
    {
        var senderPublic = Base64Url.DecodeFromChars(
            "BP4z9KsN6nGRTbVYI_c7VJSPQTBtkgcy27mlmlMoZIIgDll6e3vCYLocInmYWAmS6TlzAC8wEqKK6PBru3jl7A8");
        using var sender = ECDiffieHellman.Create(WebPushEncryption.Point(
            senderPublic, Base64Url.DecodeFromChars("yfWPiYE-n46HLnH0KqZOF1fJJU3MYrct3AELtAQ-oRw")));

        var body = WebPushEncryption.Encrypt(
            Encoding.UTF8.GetBytes("When I grow up, I want to be a watermelon"),
            Base64Url.DecodeFromChars(
                "BCVxsr7N_eNgVRqvHtD0zTZsEc6-VV-JvLexhqUzORcxaOzi6-AYWXvTBHm4bjyPjs7Vd8pZGH6SRpkNtoIAiw4"),
            Base64Url.DecodeFromChars("BTBZMqHH6r4Tts7J_aSIgg"), sender,
            Base64Url.DecodeFromChars("DGv6ra1nlYgDCS1FRnbzlw"));

        Assert.Equal(
            "DGv6ra1nlYgDCS1FRnbzlwAAEABBBP4z9KsN6nGRTbVYI_c7VJSPQTBtkgcy27mlmlMoZIIgDll6e3vCYLocInmYWAmS6TlzAC8wEqKK6PBru3jl"
            + "7A_yl95bQpu6cVPTpK4Mqgkf1CXztLVBSt2Ks3oZwbuwXPXLWyouBWLVWGNWQexSgSxsj_Qulcy4a-fN",
            Base64Url.EncodeToString(body));
    }

    [Theory]
    [InlineData("https://fcm.googleapis.com/fcm/send/abc", true)]
    [InlineData("https://updates.push.services.mozilla.com/wpush/v2/abc", true)]
    [InlineData("https://web.push.apple.com/abc", true)]
    [InlineData("http://fcm.googleapis.com/abc", false)]
    [InlineData("https://fcm.googleapis.com:8443/abc", false)]
    [InlineData("https://fcm.googleapis.com.exemplo.com/abc", false)]
    [InlineData("https://127.0.0.1/abc", false)]
    public void So_chama_provedor_conhecido(string endpoint, bool known)
    {
        var token = Base64Url.EncodeToString(JsonSerializer.SerializeToUtf8Bytes(
            new { endpoint, p256dh = "a", auth = "b" }));

        Assert.Equal(known, WebPushSubscription.Parse(token) is not null);
    }

    [Theory]
    [InlineData("token-do-android")]
    [InlineData("bnVsbA")]
    public void Token_que_nao_e_inscricao_nao_quebra(string token) => Assert.Null(WebPushSubscription.Parse(token));
}
