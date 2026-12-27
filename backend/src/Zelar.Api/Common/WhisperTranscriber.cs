using System.Net.Http.Headers;

namespace Zelar.Api.Common;

/// <summary>
/// O servidor próprio do Whisper (<c>Transcription:Url</c>): o áudio não sai para fornecedor nenhum.
/// </summary>
public class WhisperTranscriber(HttpClient http) : ITranscriber
{
    // O modelo olha 30 s de uma vez, 50 posições por segundo. Numa frase curta, olhar só o trecho falado leva um
    // terço do tempo; com menos posições que o mínimo, ele começa a errar.
    private const int PositionsPerSecond = 50;
    private const int MinPositions = 512;
    private const int MaxPositions = 1500;
    private const int SpareSeconds = 2;

    private record Answer(string Text);

    public async Task<string> TranscribeAsync(
        Stream audio, string mimeType, int? seconds, CancellationToken cancellationToken)
    {
        using var file = new StreamContent(audio);
        file.Headers.ContentType = new MediaTypeHeaderValue(mimeType);
        using var form = new MultipartFormDataContent
        {
            { file, "file", "audio" },
            { new StringContent("pt"), "language" },
            { new StringContent("json"), "response_format" },
        };
        if ((seconds + SpareSeconds) * PositionsPerSecond is { } positions and < MaxPositions)
        {
            form.Add(new StringContent($"{Math.Max(positions, MinPositions)}"), "audio_ctx");
        }

        using var response = await http.PostAsync((Uri?)null, form, cancellationToken);
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<Answer>(cancellationToken))!.Text;
    }
}
