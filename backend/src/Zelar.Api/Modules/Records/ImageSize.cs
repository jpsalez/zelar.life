using System.Buffers.Binary;

namespace Zelar.Api.Modules.Records;

/// <summary>A largura e a altura de um JPEG, PNG ou WebP, lidas dos cabeçalhos, sem abrir a imagem.</summary>
public static class ImageSize
{
    /// <returns>Nulo se o cabeçalho não diz o tamanho.</returns>
    public static (int Width, int Height)? Of(string contentType, ReadOnlySpan<byte> image)
    {
        try
        {
            return contentType switch
            {
                "image/png" => (
                    BinaryPrimitives.ReadInt32BigEndian(image[16..]),
                    BinaryPrimitives.ReadInt32BigEndian(image[20..])),
                "image/webp" => OfWebp(image),
                _ => OfJpeg(image),
            };
        }
        catch (Exception exception) when (exception is ArgumentOutOfRangeException or IndexOutOfRangeException)
        {
            return null;
        }
    }

    private static (int, int)? OfJpeg(ReadOnlySpan<byte> image)
    {
        for (var position = 2; position + 9 <= image.Length;)
        {
            var marker = image[position + 1];
            // Início de quadro (SOF): C0 a CF, menos as tabelas C4, C8 e CC.
            if (marker is >= 0xC0 and <= 0xCF and not (0xC4 or 0xC8 or 0xCC))
            {
                return (
                    BinaryPrimitives.ReadUInt16BigEndian(image[(position + 7)..]),
                    BinaryPrimitives.ReadUInt16BigEndian(image[(position + 5)..]));
            }

            // Depois do cabeçalho de varredura só há dados comprimidos.
            if (marker == 0xDA)
            {
                break;
            }

            position += marker == 0xFF ? 1 : 2 + BinaryPrimitives.ReadUInt16BigEndian(image[(position + 2)..]);
        }

        return null;
    }

    private static (int, int)? OfWebp(ReadOnlySpan<byte> image)
    {
        var data = image[20..];
        var type = image[12..16];
        if (type.SequenceEqual("VP8X"u8))
        {
            return (1 + ReadUInt24(data[4..]), 1 + ReadUInt24(data[7..]));
        }

        if (type.SequenceEqual("VP8 "u8))
        {
            return (
                BinaryPrimitives.ReadUInt16LittleEndian(data[6..]) & 0x3FFF,
                BinaryPrimitives.ReadUInt16LittleEndian(data[8..]) & 0x3FFF);
        }

        if (!type.SequenceEqual("VP8L"u8))
        {
            return null;
        }

        // Depois da assinatura, 14 bits de largura e 14 de altura, cada um menos 1.
        var bits = BinaryPrimitives.ReadUInt32LittleEndian(data[1..]);
        return ((int)(bits & 0x3FFF) + 1, (int)((bits >> 14) & 0x3FFF) + 1);
    }

    private static int ReadUInt24(ReadOnlySpan<byte> bytes) => bytes[0] | (bytes[1] << 8) | (bytes[2] << 16);
}
