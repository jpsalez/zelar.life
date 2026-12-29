using System.Text;
using Pgvector;

namespace Zelar.Api.Common;

/// <summary>
/// O EmbeddingGemma num servidor próprio (<c>Embeddings:Url</c>): o texto não sai para fornecedor nenhum. Trocar de
/// modelo pede esvaziar <c>KnowledgeVectors</c>, porque vetores de modelos diferentes não se comparam.
/// </summary>
public class GemmaEmbedder(HttpClient http, ILogger<GemmaEmbedder> logger) : IEmbedder
{
    public const int Dimensions = 768;

    // A janela do modelo é de 2.048 tokens, e nenhum token tem menos de um byte. Um texto maior seria recusado
    // junto com o lote inteiro, a cada rodada do indexador.
    private const int MaxBytes = 2000;
    private static readonly TimeSpan QuestionTimeout = TimeSpan.FromSeconds(3);

    private record Item(int Index, float[] Embedding);

    private record Answer(Item[] Data);

    public async Task<Vector?> EmbedQuestionAsync(string question, CancellationToken cancellationToken)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(QuestionTimeout);
        try
        {
            return (await EmbedAsync([$"task: search result | query: {Clip(question)}"], timeout.Token))[0];
        }
        catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
        {
            logger.LogWarning("Busca sem vetores: {Reason}", exception.GetType().Name);
            return null;
        }
    }

    public Task<Vector[]> EmbedTextsAsync(IEnumerable<string> texts, CancellationToken cancellationToken) =>
        EmbedAsync([.. texts.Select(text => $"title: none | text: {Clip(text)}")], cancellationToken);

    // Os prefixos são os que o modelo foi treinado para receber.
    private async Task<Vector[]> EmbedAsync(string[] input, CancellationToken cancellationToken)
    {
        using var response = await http.PostAsJsonAsync((Uri?)null, new { input }, cancellationToken);
        response.EnsureSuccessStatusCode();
        var answer = (await response.Content.ReadFromJsonAsync<Answer>(cancellationToken))!;
        return answer.Data.Length == input.Length
            ? [.. answer.Data.OrderBy(item => item.Index).Select(item => new Vector(item.Embedding))]
            : throw new InvalidDataException("Faltam vetores na resposta.");
    }

    private static string Clip(string text)
    {
        var bytes = Encoding.UTF8.GetBytes(text);
        return bytes.Length > MaxBytes ? Encoding.UTF8.GetString(bytes, 0, MaxBytes) : text;
    }
}
