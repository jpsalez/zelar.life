using System.ComponentModel.DataAnnotations;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using Zelar.Api.Common;

namespace Zelar.Api.Modules.Assistant;

/// <param name="ChoiceOf">A pergunta que este texto responde.</param>
public record MessageDraft(Guid Id, [property: Required, StringLength(4000)] string Text, Guid? ChoiceOf = null);

/// <summary>Cartão do que uma ferramenta gravou.</summary>
public record Saved(
    string Kind, string Title, string Detail,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Mark = null);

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
}

/// <summary>A parte da mensagem montada pelo servidor, guardada como o front a lê.</summary>
public record ReplyBody
{
    public string Text { get; init; } = "";

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public Saved[]? Saved { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public ActionLine? Action { get; init; }

    /// <summary>O cartão que pede algo da pessoa; nulo numa resposta comum.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Kind { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Question { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string[]? Options { get; init; }

    /// <summary>O que a pessoa fez no cartão.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Resolved { get; init; }

    public string ToJson() => JsonSerializer.Serialize(this, ApiJson.Options);
}

public record Message : ReplyBody
{
    public Guid Id { get; init; }
    public MessageFrom From { get; init; }
    public DateTimeOffset CreatedAt { get; init; }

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
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] JsonNode? After,
    DateTimeOffset CreatedAt, DateTimeOffset UndoUntil,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] DateTimeOffset? UndoneAt,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] Guid? UndoneBy)
{
    public static AgentActionResponse From(AgentAction action, string userName) => new(
        action.Id, action.Seq, action.UserId, userName, action.Tool, action.Level, action.EntityType,
        action.EntityId, action.After is null ? null : JsonNode.Parse(action.After), action.CreatedAt,
        action.UndoUntil, action.UndoneAt, action.UndoneBy);
}
