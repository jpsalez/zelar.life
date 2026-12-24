using System.Buffers.Binary;
using System.Text;

namespace Zelar.Api.Modules.Records;

/// <summary>
/// Reconhece JPEG, PNG e WebP pelo conteúdo e tira os metadados (EXIF com local e aparelho, XMP, comentários) sem
/// recodificar a imagem. O que vem depois do fim da imagem também sai.
/// </summary>
public static class ImageMetadata
{
    // Só passa o que desenha a imagem: o resto (EXIF, texto, C2PA, dados do fabricante) sai, conhecido ou não.
    private static readonly HashSet<string> PngChunks =
    [
        "IHDR", "PLTE", "IDAT", "IEND", "tRNS", "gAMA", "cHRM", "sRGB", "iCCP", "sBIT", "pHYs", "bKGD", "cICP",
        "acTL", "fcTL", "fdAT",
    ];

    private static readonly HashSet<string> WebpChunks = ["VP8X", "VP8 ", "VP8L", "ALPH", "ANIM", "ANMF", "ICCP"];

    private static ReadOnlySpan<byte> PngSignature => [0x89, (byte)'P', (byte)'N', (byte)'G', 13, 10, 26, 10];

    /// <returns>Nulo se o conteúdo não é um dos três tipos ou está malformado.</returns>
    public static (string ContentType, byte[] Content)? Strip(byte[] file)
    {
        try
        {
            return file switch
            {
                [0xFF, 0xD8, ..] => ("image/jpeg", StripJpeg(file)),
                _ when file.AsSpan().StartsWith(PngSignature) => ("image/png", StripPng(file)),
                [(byte)'R', (byte)'I', (byte)'F', (byte)'F', _, _, _, _,
                    (byte)'W', (byte)'E', (byte)'B', (byte)'P', ..] => ("image/webp", StripWebp(file)),
                _ => null,
            };
        }
        // Tamanhos que passam do fim do arquivo.
        catch (Exception exception) when (exception
            is ArgumentException or IndexOutOfRangeException or OverflowException or InvalidDataException)
        {
            return null;
        }
    }

    private static byte[] StripJpeg(byte[] file)
    {
        var output = new MemoryStream(file.Length);
        output.Write(file, 0, 2);
        var position = 2;
        while (true)
        {
            if (file[position] != 0xFF)
            {
                throw new InvalidDataException();
            }

            var marker = file[position + 1];
            // Bytes FF de enchimento antes do marcador.
            if (marker == 0xFF)
            {
                position++;
                continue;
            }

            if (marker == 0xD9)
            {
                output.Write(file, position, 2);
                return output.ToArray();
            }

            var end = position + 2 + BinaryPrimitives.ReadUInt16BigEndian(file.AsSpan(position + 2));
            // Depois do cabeçalho de varredura vêm os dados comprimidos, até o próximo marcador.
            if (marker == 0xDA)
            {
                end = NextMarker(file, end);
            }

            WriteSegment(output, marker, file.AsSpan(position, end - position));
            position = end;
        }
    }

    private static void WriteSegment(MemoryStream output, byte marker, ReadOnlySpan<byte> segment)
    {
        if (marker == 0xE1 && Orientation(segment) is { } orientation)
        {
            output.Write(OrientationOnly(orientation));
        }
        else if (!IsJpegMetadata(marker, segment))
        {
            output.Write(segment);
        }
    }

    private static int NextMarker(byte[] file, int position)
    {
        // FF 00 é um byte da imagem; FF D0 a D7 são reinícios dentro da varredura.
        while (file[position] != 0xFF || file[position + 1] is 0 or 0xFF or (>= 0xD0 and <= 0xD7))
        {
            position++;
        }

        return position;
    }

    /// <summary>
    /// Ficam o JFIF (E0, não o JFXX, que leva miniatura), o perfil de cor (E2) e o Adobe (EE), que diz como ler as
    /// cores.
    /// </summary>
    private static bool IsJpegMetadata(byte marker, ReadOnlySpan<byte> segment) => marker switch
    {
        0xE0 => !segment[4..].StartsWith("JFIF\0"u8),
        0xEE => false,
        0xE2 => !segment[4..].StartsWith("ICC_PROFILE\0"u8),
        >= 0xE1 and <= 0xEF or 0xFE => true,
        _ => false,
    };

    /// <summary>A orientação é o único dado do EXIF que fica: sem ela a foto do celular aparece deitada.</summary>
    private static ushort? Orientation(ReadOnlySpan<byte> segment)
    {
        if (segment.Length < 18 || !segment[4..].StartsWith("Exif\0\0"u8))
        {
            return null;
        }

        var tiff = segment[10..];
        var little = tiff[0] == (byte)'I';
        var directory = checked((int)ReadUInt32(tiff[4..], little));
        for (var entry = 0; entry < ReadUInt16(tiff[directory..], little); entry++)
        {
            var field = tiff[(directory + 2 + (entry * 12))..];
            if (ReadUInt16(field, little) == 0x0112)
            {
                var value = ReadUInt16(field[8..], little);
                return value is >= 2 and <= 8 ? value : null;
            }
        }

        return null;
    }

    private static ushort ReadUInt16(ReadOnlySpan<byte> bytes, bool little) => little
        ? BinaryPrimitives.ReadUInt16LittleEndian(bytes)
        : BinaryPrimitives.ReadUInt16BigEndian(bytes);

    private static uint ReadUInt32(ReadOnlySpan<byte> bytes, bool little) => little
        ? BinaryPrimitives.ReadUInt32LittleEndian(bytes)
        : BinaryPrimitives.ReadUInt32BigEndian(bytes);

    /// <summary>Um APP1 com um TIFF de um só campo.</summary>
    private static byte[] OrientationOnly(ushort orientation) =>
    [
        0xFF, 0xE1, 0, 34, (byte)'E', (byte)'x', (byte)'i', (byte)'f', 0, 0,
        (byte)'M', (byte)'M', 0, 42, 0, 0, 0, 8,
        0, 1, 0x01, 0x12, 0, 3, 0, 0, 0, 1, 0, (byte)orientation, 0, 0,
        0, 0, 0, 0,
    ];

    private static byte[] StripPng(byte[] file)
    {
        var output = new MemoryStream(file.Length);
        output.Write(PngSignature);
        var position = PngSignature.Length;
        while (true)
        {
            // Tamanho, tipo, dados e CRC.
            var length = checked(12 + (int)BinaryPrimitives.ReadUInt32BigEndian(file.AsSpan(position)));
            var chunk = file.AsSpan(position, length);
            var type = Encoding.ASCII.GetString(chunk[4..8]);
            if (PngChunks.Contains(type))
            {
                output.Write(chunk);
            }

            if (type == "IEND")
            {
                return output.ToArray();
            }

            position += length;
        }
    }

    private static byte[] StripWebp(byte[] file)
    {
        var total = checked(8 + (int)BinaryPrimitives.ReadUInt32LittleEndian(file.AsSpan(4)));
        var output = new MemoryStream(file.Length);
        output.Write(file, 0, 12);
        for (var position = 12; position < total;)
        {
            var size = checked((int)BinaryPrimitives.ReadUInt32LittleEndian(file.AsSpan(position + 4)));
            // Dados de tamanho ímpar levam um byte de enchimento.
            var length = checked(8 + size + (size % 2));
            var chunk = file.AsSpan(position, length);
            var type = Encoding.ASCII.GetString(chunk[..4]);
            if (type == "VP8X")
            {
                output.Write(WithoutMetadataFlags(chunk));
            }
            else if (WebpChunks.Contains(type))
            {
                output.Write(chunk);
            }

            position += length;
        }

        var content = output.ToArray();
        BinaryPrimitives.WriteUInt32LittleEndian(content.AsSpan(4), (uint)(content.Length - 8));
        return content;
    }

    /// <summary>Uma cópia do VP8X sem os bits que anunciam EXIF e XMP.</summary>
    private static byte[] WithoutMetadataFlags(ReadOnlySpan<byte> header)
    {
        var copy = header.ToArray();
        copy[8] &= unchecked((byte)~0x0C);
        return copy;
    }
}
