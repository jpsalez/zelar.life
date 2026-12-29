using System.ComponentModel.DataAnnotations;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using Zelar.Api.Common;

namespace Zelar.Api.Modules.Assistant;

/// <param name="ChoiceOf">A pergunta que este texto responde.</param>
/// <param name="Screen">De que tela a pessoa falou: ajuda a entender o pedido, nunca é permissão.</param>
public record MessageDraft(
    Guid Id, [property: Required, StringLength(MessageDraft.MaxTextLength)] string Text, Guid? ChoiceOf = null,
    [property: AllowedValues(
        null, "tasks", "schedule", "inbox", "handoff", "plan", "supplies", "report", "file", "care")]
    string? Screen = null)
{
    public const int MaxTextLength = 4000;
}

/// <summary>Cartão do que uma ferramenta gravou.</summary>
public record Saved(string Kind, string Title, string Detail);

/// <summary>A tela de onde a informação veio.</summary>
public record Source(string Label, string To);

/// <summary>A linha que diz o que o assistente fez para responder.</summary>
public record ActionLine(
    string Agent, string Summary, string[] Details,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] Source? Source)
{
    /// <returns>Nulo se nada foi consultado. O link é o da última consulta.</returns>
    public static ActionLine? Consulted(IReadOnlyCollection<Source> sources) => sources.Count == 0
        ? null
        : new(
            "Agente de consulta",
            $"Consultou: {string.Join(", ", sources.Select(source => source.Label).Distinct())}",
            [], sources.Last());
}

public static class ReplyKind
{
    public const string Choice = "choice";
    public const string Confirm = "confirm";
    public const string NoPermission = "no-permission";
    public const string Rewrite = "rewrite";
}

/// <summary>A emergência que a mensagem abriu: o front mostra a tela dela.</summary>
public record EmergencyCard(Guid Id);

/// <summary>O que a pessoa vê antes de confirmar, e o que é gravado.</summary>
public record CardChange(string Title, string Before, string After);

/// <summary>A parte da mensagem montada pelo servidor, guardada como o front a lê.</summary>
public record ReplyBody
{
    public string Text { get; init; } = "";

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public Saved[]? Saved { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public ActionLine? Action { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public EmergencyCard? Emergency { get; init; }

    /// <summary>O cartão que pede algo da pessoa; nulo numa resposta comum.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Kind { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Question { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string[]? Options { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public CardChange? Change { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Original { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Rewritten { get; init; }

    /// <summary>O texto de quem não pode mudar, para mandar ao responsável.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Suggestion { get; init; }

    /// <summary>O que a pessoa fez no cartão.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Resolved { get; init; }

    /// <summary>A ferramenta de uma proposta, para o modelo saber depois o que a pessoa fez com ela.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Tool { get; init; }

    /// <summary>O relatório que a confirmação gerou, para a tela abrir.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public Guid? ReportId { get; init; }

    public string ToJson() => JsonSerializer.Serialize(this, ApiJson.Options);

    public static ReplyBody Parse(string json) => JsonSerializer.Deserialize<ReplyBody>(json, ApiJson.Options)!;
}

public record Message : ReplyBody
{
    public Guid Id { get; init; }
    public MessageFrom From { get; init; }
    public DateTimeOffset CreatedAt { get; init; }

    /// <summary>Só na resposta da confirmação de um convite: o código nunca é guardado.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? InvitationCode { get; init; }

    /// <summary>Se o Zelar mandou esse convite por e-mail.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool InvitationEmailed { get; init; }

    public static Message Of(AssistantMessage message) =>
        JsonSerializer.Deserialize<Message>(message.Reply!, ApiJson.Options)! with
        {
            Id = message.Id,
            From = message.From,
            CreatedAt = message.CreatedAt,
        };
}

public record MessagePage(Message[] Messages, string? NextCursor);

/// <summary>O que o responsável vê do que o assistente fez, sem texto de conversa.</summary>
public record AgentActionResponse(
    Guid Id, long Seq, Guid UserId, string UserName, string Tool, int Level, string EntityType, Guid EntityId,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] JsonNode? Before,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] JsonNode? After,
    DateTimeOffset CreatedAt,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] DateTimeOffset? UndoUntil,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] DateTimeOffset? UndoneAt,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] Guid? UndoneBy)
{
    public static AgentActionResponse From(AgentAction action, string userName) => new(
        action.Id, action.Seq, action.UserId, userName, action.Tool, action.Level, action.EntityType,
        action.EntityId, Parse(action.Before), Parse(action.After), action.CreatedAt, action.UndoUntil,
        action.UndoneAt, action.UndoneBy);

    private static JsonNode? Parse(string? json) => json is null ? null : JsonNode.Parse(json);
}

/// <summary>Uma proposta de quem exporta que ainda espera confirmação.</summary>
public record ExportedProposal(string Tool, JsonNode Command, DateTimeOffset ExpiresAt);
