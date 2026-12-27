namespace Zelar.Api.Common;

public static class AudioSignature
{
    public const string UnknownMessage = "Envie um áudio WebM, Ogg ou MP4.";

    /// <summary>O tipo vem da assinatura do conteúdo, não do que o aparelho declarou; nulo se não for áudio.</summary>
    public static string? MimeTypeOf(ReadOnlySpan<byte> content) => content[..Math.Min(content.Length, 8)] switch
    {
        // EBML, o começo do WebM.
        [0x1A, 0x45, 0xDF, 0xA3, ..] => "audio/webm",
        [(byte)'O', (byte)'g', (byte)'g', (byte)'S', ..] => "audio/ogg",
        [_, _, _, _, (byte)'f', (byte)'t', (byte)'y', (byte)'p'] => "audio/mp4",
        _ => null,
    };
}
