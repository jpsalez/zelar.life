using System.ComponentModel.DataAnnotations;
using System.Text.Json;
using System.Text.Json.Serialization;
using Zelar.Api.Common;

namespace Zelar.Api.Modules.Assistant;

public record MessageDraft(Guid Id, [property: Required, StringLength(4000)] string Text);

/// <summary>Cartão do que uma ferramenta gravou.</summary>
public record Saved(
    string Kind, string Title, string Detail,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Mark = null);

/// <summary>A parte da mensagem montada pelo servidor, guardada como o front a lê.</summary>
public record ReplyBody(
    string Text,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] Saved[]? Saved = null)
{
    public string ToJson() => JsonSerializer.Serialize(this, ApiJson.Options);
}

public record Message(
    Guid Id, MessageFrom From, DateTimeOffset CreatedAt, string Text,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] Saved[]? Saved)
{
    public static Message Of(AssistantMessage message)
    {
        var body = JsonSerializer.Deserialize<ReplyBody>(message.Reply!, ApiJson.Options)!;
        return new(message.Id, message.From, message.CreatedAt, body.Text, body.Saved);
    }
}

public record MessagePage(Message[] Messages, string? NextCursor);
