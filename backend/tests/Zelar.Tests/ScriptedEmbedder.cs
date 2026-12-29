using Pgvector;
using Zelar.Api.Common;

namespace Zelar.Tests;

/// <summary>Um eixo por assunto: textos do mesmo assunto apontam para o mesmo lado, sem palavra em comum.</summary>
public sealed class ScriptedEmbedder : IEmbedder
{
    private static readonly string[][] Subjects = [["acordada", "descansou"], ["escorregou", "caiu"], ["xadrez"]];

    /// <summary>Se o serviço responde.</summary>
    public bool Works { get; set; } = true;

    /// <summary>O modelo de verdade, no lugar do roteiro.</summary>
    public IEmbedder? Real { get; set; }

    public List<string> Embedded { get; } = [];

    public static Vector Of(string text)
    {
        var axes = new float[GemmaEmbedder.Dimensions];
        var subject = Array.FindIndex(
            Subjects, words => words.Any(word => text.Contains(word, StringComparison.OrdinalIgnoreCase)));
        axes[subject + 1] = 1;
        return new(axes);
    }

    public Task<Vector?> EmbedQuestionAsync(string question, CancellationToken cancellationToken) =>
        Real?.EmbedQuestionAsync(question, cancellationToken) ?? Task.FromResult(Works ? Of(question) : null);

    public Task<Vector[]> EmbedTextsAsync(IEnumerable<string> texts, CancellationToken cancellationToken)
    {
        if (Real is not null)
        {
            return Real.EmbedTextsAsync(texts, cancellationToken);
        }

        string[] all = [.. texts];
        Embedded.AddRange(all);
        return Task.FromResult<Vector[]>([.. all.Select(Of)]);
    }
}
