using System.Buffers.Binary;
using System.Text;
using Zelar.Api.Modules.Records;

namespace Zelar.Tests;

public class ImageMetadataTests
{
    [Fact]
    public void Jpeg_loses_exif_comments_and_trailing_data_but_keeps_orientation()
    {
        byte[] exif =
        [
            .. "Exif\0\0"u8, .. "II"u8, 42, 0, 8, 0, 0, 0, 1, 0, 0x12, 0x01, 3, 0, 1, 0, 0, 0, 6, 0, 0, 0,
            0, 0, 0, 0, .. "GPS secreto"u8,
        ];
        // FF 00 e o reinício D0 fazem parte dos dados comprimidos.
        byte[] scan = [.. Segment(0xDA, [1]), 0x12, 0xFF, 0, 0xFF, 0xD0, 0x34];
        byte[] photo =
        [
            0xFF, 0xD8, .. Segment(0xE1, exif), .. Segment(0xFE, "comentario secreto"u8), .. scan, 0xFF, 0xD9,
            .. "segunda imagem secreta"u8,
        ];

        var (contentType, content) = ImageMetadata.Strip(photo)!.Value;

        Assert.Equal("image/jpeg", contentType);
        Assert.DoesNotContain("secret", Text(content));
        Assert.Equal(6, content[31]);
        Assert.Equal([.. scan, 0xFF, 0xD9], content[^(scan.Length + 2)..]);
        Assert.Equal(content, ImageMetadata.Strip(content)!.Value.Content);
    }

    [Fact]
    public void Jpeg_loses_the_jfxx_thumbnail_but_keeps_jfif_and_adobe()
    {
        byte[] kept = [.. Segment(0xE0, "JFIF\0"u8), .. Segment(0xEE, "Adobe"u8)];
        byte[] photo = [0xFF, 0xD8, .. kept, .. Segment(0xE0, "JFXX\0secreto"u8), 0xFF, 0xD9];

        var content = ImageMetadata.Strip(photo)!.Value.Content;

        Assert.Equal([0xFF, 0xD8, .. kept, 0xFF, 0xD9], content);
    }

    [Fact]
    public void Jpeg_with_fill_bytes_before_a_marker_is_accepted()
    {
        byte[] table = Segment(0xDB, [1]);
        byte[] photo = [0xFF, 0xD8, 0xFF, 0xFF, .. table, 0xFF, 0xFF, 0xD9];

        var content = ImageMetadata.Strip(photo)!.Value.Content;

        Assert.Equal([0xFF, 0xD8, .. table, 0xFF, 0xD9], content);
    }

    [Fact]
    public void Png_keeps_only_the_chunks_that_draw_the_image()
    {
        byte[] signature = [0x89, .. "PNG\r\n"u8, 0x1A, (byte)'\n'];
        byte[] kept = [.. Chunk("IDAT", "pixels"), .. Chunk("IEND", "")];
        byte[] photo = [.. signature, .. Chunk("eXIf", "secreto"), .. Chunk("tEXt", "secreto"), .. Chunk("caBX", "secreto"), .. kept];

        var (contentType, content) = ImageMetadata.Strip(photo)!.Value;

        Assert.Equal("image/png", contentType);
        Assert.Equal([.. signature, .. kept], content);
        Assert.Null(ImageMetadata.Strip(photo[..^4]));
    }

    [Fact]
    public void Webp_keeps_only_image_chunks_without_changing_the_input()
    {
        byte[] photo = Riff(
            [.. WebpChunk("VP8X", "\u000C\0\0\0\0\0\0\0\0\0"), .. WebpChunk("VP8 ", "pixels"),
                .. WebpChunk("EXIF", "secreto"), .. WebpChunk("XMP ", "secreto"), .. WebpChunk("C2PA", "secreto")]);
        var original = photo.ToArray();

        var (contentType, content) = ImageMetadata.Strip(photo)!.Value;

        Assert.Equal("image/webp", contentType);
        Assert.Equal(Riff([.. WebpChunk("VP8X", "\0\0\0\0\0\0\0\0\0\0"), .. WebpChunk("VP8 ", "pixels")]), content);
        Assert.Equal(original, photo);
        Assert.Null(ImageMetadata.Strip(photo[..^4]));
    }

    private static string Text(byte[] content) => Encoding.Latin1.GetString(content);

    private static byte[] Segment(byte marker, ReadOnlySpan<byte> data) =>
        [0xFF, marker, (byte)((data.Length + 2) >> 8), (byte)(data.Length + 2), .. data];

    // O CRC não é conferido.
    private static byte[] Chunk(string type, string data) =>
        [0, 0, 0, (byte)data.Length, .. Encoding.ASCII.GetBytes(type + data), 0, 0, 0, 0];

    private static byte[] WebpChunk(string type, string data) =>
    [
        .. Encoding.ASCII.GetBytes(type), (byte)data.Length, 0, 0, 0, .. Encoding.ASCII.GetBytes(data),
        .. new byte[data.Length % 2],
    ];

    private static byte[] Riff(byte[] chunks)
    {
        byte[] file = [.. "RIFF"u8, 0, 0, 0, 0, .. "WEBP"u8, .. chunks];
        BinaryPrimitives.WriteUInt32LittleEndian(file.AsSpan(4), (uint)(file.Length - 8));
        return file;
    }
}
