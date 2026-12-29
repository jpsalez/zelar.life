using Pgvector;

namespace Zelar.Api.Modules.Assistant;

public enum KnowledgeSource
{
    Fact,
    Record,
    Handoff,
    HandoffNote,
}

/// <summary>
/// O sentido de um texto da base de conhecimento. O texto fica só na origem. Gravado pelo
/// <see cref="KnowledgeIndexer"/>.
/// </summary>
public class KnowledgeVector
{
    public required KnowledgeSource Source { get; init; }
    public required Guid SourceId { get; init; }
    public required Guid PatientId { get; init; }

    /// <summary>O <c>xmin</c> da origem quando o vetor foi calculado; outro valor pede novo cálculo.</summary>
    public required uint SourceVersion { get; set; }
    public required Vector Embedding { get; set; }
}
