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

/// <summary>
/// O que o assistente fez a pedido de alguém (contrato 8, proteção 4). Não leva a frase da pessoa nem texto de relato.
/// </summary>
public class AgentAction
{
    /// <summary>Derivado da mensagem, da ferramenta e da posição: o reenvio encontra o que já foi feito.</summary>
    public required Guid Id { get; init; }

    /// <summary>A ordem em que foram feitas.</summary>
    public long Seq { get; init; }
    public required Guid PatientId { get; init; }
    public required Guid UserId { get; init; }

    /// <summary>A mensagem da pessoa.</summary>
    public required Guid MessageId { get; init; }
    public required string Tool { get; init; }
    public required int Level { get; init; }
    public required string EntityType { get; init; }
    public required Guid EntityId { get; init; }
    public string? Before { get; init; }
    public string? After { get; init; }
    public required DateTimeOffset CreatedAt { get; init; }

    /// <summary>Nulo no nível 3, que não se desfaz.</summary>
    public DateTimeOffset? UndoUntil { get; init; }
    public DateTimeOffset? UndoneAt { get; set; }
    public Guid? UndoneBy { get; set; }
}

/// <summary>
/// Uma mudança de nível 3 esperando a confirmação de quem a pediu. Sai ao confirmar, cancelar ou vencer.
/// </summary>
public class PendingAction
{
    public Guid Id { get; init; } = Guid.CreateVersion7();
    public required Guid PatientId { get; init; }
    public required Guid UserId { get; init; }

    /// <summary>A mensagem da pessoa.</summary>
    public required Guid MessageId { get; init; }
    public required string Tool { get; init; }

    /// <summary>Os dados exatos que a confirmação grava.</summary>
    public required string Command { get; init; }
    public required DateTimeOffset ExpiresAt { get; init; }
}
