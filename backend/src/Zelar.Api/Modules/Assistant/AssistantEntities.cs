namespace Zelar.Api.Modules.Assistant;

/// <summary>Uma por pessoa e paciente, e só ela a vê.</summary>
public class Conversation
{
    public Guid Id { get; init; } = Guid.CreateVersion7();
    public required Guid PatientId { get; init; }
    public required Guid UserId { get; init; }
    public required DateTimeOffset CreatedAt { get; init; }

    /// <summary>A conversa que o modelo enxerga; a tela mostra todas.</summary>
    public int Segment { get; set; }

    /// <summary>O que, mudando, obriga a começar outro segmento.</summary>
    public string SegmentKey { get; set; } = "";
}

public enum MessageFrom
{
    Person,
    Assistant,
    Tool,
    System,
}

public class AssistantMessage
{
    public Guid Id { get; init; } = Guid.CreateVersion7();
    public required Guid ConversationId { get; init; }
    public required int Segment { get; init; }
    public long Seq { get; set; }
    public required MessageFrom From { get; init; }

    /// <summary>Os blocos como vão para a API. Nulo: a mensagem não faz parte do histórico do modelo.</summary>
    public string? Content { get; set; }

    /// <summary>O que o front vê. Nulo nas mensagens internas.</summary>
    public string? Reply { get; set; }

    public Guid? ReplyToId { get; set; }
    public string? Model { get; init; }
    public long InputTokens { get; init; }
    public long OutputTokens { get; init; }
    public long CacheReadTokens { get; init; }
    public long CacheWriteTokens { get; init; }
    public DateTimeOffset CreatedAt { get; set; }
}

public enum TurnStatus
{
    Processing,
    Done,
    Failed,
}

/// <summary>A trava de um turno por conversa.</summary>
public class AssistantTurn
{
    public required Guid MessageId { get; init; }
    public required Guid ConversationId { get; init; }
    public TurnStatus Status { get; set; }
    public DateTimeOffset StartedAt { get; set; }

    /// <summary>Cada tentativa chama o modelo e conta no limite diário.</summary>
    public int Attempts { get; set; }
}

/// <summary>O que o assistente guarda do "Jeito dela"; só o responsável muda (contrato 8, proteção 6).</summary>
public class PatientMemory
{
    public required Guid PatientId { get; init; }
    public required string Text { get; set; }
    public required Guid UpdatedBy { get; set; }
    public required DateTimeOffset UpdatedAt { get; set; }
    public uint Version { get; set; }
}
