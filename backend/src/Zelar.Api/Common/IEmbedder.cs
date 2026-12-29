using Pgvector;

namespace Zelar.Api.Common;

/// <summary>Transforma texto em vetor: textos de sentido parecido ficam próximos.</summary>
public interface IEmbedder
{
    /// <returns>Nulo sem o serviço ou se ele falhar: quem busca segue só com as palavras.</returns>
    Task<Vector?> EmbedQuestionAsync(string question, CancellationToken cancellationToken);

    /// <summary>Falha é exceção.</summary>
    Task<Vector[]> EmbedTextsAsync(IEnumerable<string> texts, CancellationToken cancellationToken);
}

/// <summary>Sem <c>Embeddings:Url</c>, a busca é só por palavras.</summary>
public class NoEmbedder : IEmbedder
{
    public Task<Vector?> EmbedQuestionAsync(string question, CancellationToken cancellationToken) =>
        Task.FromResult<Vector?>(null);

    public Task<Vector[]> EmbedTextsAsync(IEnumerable<string> texts, CancellationToken cancellationToken) =>
        throw new NotSupportedException("Falta Embeddings:Url.");
}
