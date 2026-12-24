using Zelar.Api.Common;
using Zelar.Api.Data;

namespace Zelar.Api.Modules.Assistant;

public record Transcript(string Text);

/// <summary>
/// Voz para texto (5.7), no chat e nos motivos: o texto volta para a pessoa revisar, e nada é gravado. A duração
/// (até 2 min) fica com o aparelho e o fornecedor, porque ler a do contêiner exigiria biblioteca.
/// </summary>
public class VoiceTranscription(
    ITranscriber transcriber, ZelarDbContext database, TranscriptionLimiter limiter, TimeProvider clock,
    ILogger<VoiceTranscription> logger)
{
    private const int MaxSizeMegabytes = 10;
    private const int MaxAudioBytes = MaxSizeMegabytes * 1024 * 1024;
    // O corpo leva também os cabeçalhos do multipart.
    public const int MaxBodyBytes = MaxAudioBytes + 64 * 1024;
    private static readonly TimeSpan Deadline = TimeSpan.FromSeconds(60);

    public async Task<Transcript> TranscribeAsync(
        Guid patientId, Guid userId, IFormFileCollection files, CancellationToken cancellationToken)
    {
        if (files is not [{ Name: "audio", Length: > 0 } file])
        {
            throw Invalid("Envie um áudio.");
        }

        if (file.Length > MaxAudioBytes)
        {
            throw new ApiError(413, "payload_too_large", $"O áudio passa de {MaxSizeMegabytes} MB.");
        }

        await using var audio = file.OpenReadStream();
        var mimeType = await MimeTypeOfAsync(audio, cancellationToken);
        await PatientAccess.RequireAiConsentAsync(database, patientId, cancellationToken);
        limiter.Take(userId);
        return new(await AskAsync(patientId, audio, mimeType, cancellationToken));
    }

    private async Task<string> AskAsync(
        Guid patientId, Stream audio, string mimeType, CancellationToken cancellationToken)
    {
        using var deadline = new CancellationTokenSource(Deadline, clock);
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(deadline.Token, cancellationToken);
        try
        {
            var heard = await transcriber.TranscribeAsync(audio, mimeType, linked.Token).WaitAsync(linked.Token);
            // O chat e os registros recusam o caractere nulo, e a pessoa não conseguiria enviar o que ditou.
            var text = heard.Replace("\0", "").Trim();
            if (text.Length > 0)
            {
                return text[..Math.Min(text.Length, MessageDraft.MaxTextLength)];
            }

            logger.LogWarning("Transcrição vazia no paciente {PatientId}", patientId);
        }
        catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
        {
            // Só o tipo: a mensagem do fornecedor pode trazer o que foi dito.
            logger.LogWarning(
                "Falha na transcrição no paciente {PatientId}: {Exception}", patientId, exception.GetType().Name);
        }

        throw AssistantErrors.TranscriptionFailed();
    }

    /// <summary>O tipo vem da assinatura do conteúdo, não do que o aparelho declarou.</summary>
    private static async Task<string> MimeTypeOfAsync(Stream audio, CancellationToken cancellationToken)
    {
        var header = new byte[8];
        var read = await audio.ReadAtLeastAsync(header, header.Length, false, cancellationToken);
        audio.Position = 0;
        return header.AsSpan(0, read) switch
        {
            // EBML, o começo do WebM.
            [0x1A, 0x45, 0xDF, 0xA3, ..] => "audio/webm",
            [(byte)'O', (byte)'g', (byte)'g', (byte)'S', ..] => "audio/ogg",
            [_, _, _, _, (byte)'f', (byte)'t', (byte)'y', (byte)'p'] => "audio/mp4",
            _ => throw Invalid("Envie um áudio WebM, Ogg ou MP4."),
        };
    }

    private static ApiError Invalid(string message) => new(400, "validation", message);
}
