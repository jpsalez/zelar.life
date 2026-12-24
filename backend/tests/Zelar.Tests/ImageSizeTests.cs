using Zelar.Api.Modules.Records;

namespace Zelar.Tests;

/// <summary>O tamanho da imagem, lido dos cabeçalhos de cada formato.</summary>
public class ImageSizeTests
{
    [Theory]
    // PNG: assinatura e IHDR de 800x600.
    [InlineData("image/png", "89504E470D0A1A0A0000000D494844520000032000000258")]
    // JPEG: APP0, enchimento FF e quadro progressivo (C2).
    [InlineData("image/jpeg", "FFD8FFE000040000FFFFC2000B0802580320")]
    // WebP estendido, com perdas e sem perdas.
    [InlineData("image/webp", "524946460000000057454250565038580A000000000000001F0300570200")]
    [InlineData("image/webp", "5249464600000000574542505650382000000000000000" + "9D012A20035802")]
    [InlineData("image/webp", "524946460000000057454250565038 4C000000002F1FC39500")]
    public void Le_a_largura_e_a_altura(string type, string hex) =>
        Assert.Equal((800, 600), ImageSize.Of(type, Bytes(hex)));

    [Theory]
    [InlineData("image/png", "89504E470D0A1A0A")]
    [InlineData("image/jpeg", "FFD8FFDA000212340000000000FFD9")]
    [InlineData("image/jpeg", "FFD8FFC0000B08")]
    [InlineData("image/webp", "524946460000000057454250414E494D0000000000000000")]
    public void Cabecalho_sem_tamanho_devolve_nulo(string type, string hex) =>
        Assert.Null(ImageSize.Of(type, Bytes(hex)));

    private static byte[] Bytes(string hex) => Convert.FromHexString(hex.Replace(" ", ""));
}
