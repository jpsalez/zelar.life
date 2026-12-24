namespace Zelar.Api.Common;

public interface ITranscriber
{
    /// <summary>Falha é exceção. Nem o áudio nem o texto são guardados ou vão para o log.</summary>
    Task<string> TranscribeAsync(Stream audio, string mimeType, CancellationToken cancellationToken);
}

/// <summary>Transcrição simulada até haver fornecedor.</summary>
public class FakeTranscriber(ILogger<FakeTranscriber> logger) : ITranscriber
{
    public const string Text = "Texto simulado: a transcrição de voz ainda não está ligada.";

    public Task<string> TranscribeAsync(Stream audio, string mimeType, CancellationToken cancellationToken)
    {
        logger.LogInformation("Transcrição simulada: {Bytes} bytes de {MimeType}", audio.Length, mimeType);
        return Task.FromResult(Text);
    }
}
