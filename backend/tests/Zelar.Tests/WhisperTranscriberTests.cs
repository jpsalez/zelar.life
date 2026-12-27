using System.Net.Http.Json;
using Zelar.Api.Common;

namespace Zelar.Tests;

public class WhisperTranscriberTests
{
    [Theory]
    [InlineData(4, "512")]
    [InlineData(20, "1100")]
    [InlineData(28, null)]
    [InlineData(null, null)]
    public async Task Frase_curta_olha_so_o_trecho_falado(int? seconds, string? positions)
    {
        var server = new Server();
        using var http = new HttpClient(server) { BaseAddress = new("http://voz/transcrever") };

        var text = await new WhisperTranscriber(http).TranscribeAsync(
            new MemoryStream([1]), "audio/webm", seconds, TestContext.Current.CancellationToken);

        Assert.Equal("Comeu bem.", text);
        Assert.Equal(positions, server.Fields.GetValueOrDefault("audio_ctx"));
        Assert.Equal("pt", server.Fields["language"]);
    }

    private sealed class Server : HttpMessageHandler
    {
        public Dictionary<string, string> Fields { get; } = [];

        protected override async Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request, CancellationToken cancellationToken)
        {
            foreach (var part in (MultipartFormDataContent)request.Content!)
            {
                Fields[part.Headers.ContentDisposition!.Name!] = await part.ReadAsStringAsync(cancellationToken);
            }

            return new() { Content = JsonContent.Create(new { text = "Comeu bem." }) };
        }
    }
}
