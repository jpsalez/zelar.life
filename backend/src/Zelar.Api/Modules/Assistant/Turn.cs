using System.Text.Json;

namespace Zelar.Api.Modules.Assistant;

/// <summary>Um turno em andamento: o que já existia e o que ele acrescenta, ainda não gravado.</summary>
public class Turn
{
    public required Guid PatientId { get; init; }
    public required Guid UserId { get; init; }
    public required Guid MessageId { get; init; }

    /// <summary>O que a pessoa escreveu.</summary>
    public required string PersonText { get; init; }
    public required Guid ConversationId { get; init; }
    public required int Attempt { get; init; }
    public required int Segment { get; init; }
    public required string SegmentKey { get; init; }

    /// <summary>As mensagens do segmento, vindas do banco.</summary>
    public required AssistantMessage[] History { get; init; }

    /// <summary>O "Contexto do app" deste turno, como vai para a API.</summary>
    public required string Context { get; init; }

    /// <summary>A emergência que o texto da pessoa abriu.</summary>
    public EmergencyAlert? Alert { get; set; }

    public List<AssistantMessage> Added { get; } = [];

    /// <summary>O que as ferramentas gravaram: não se desfaz por uma falha posterior.</summary>
    public List<Saved> Saved { get; } = [];

    /// <summary>O que foi consultado para responder.</summary>
    public List<Source> Sources { get; } = [];

    /// <summary>Quantas ferramentas já foram chamadas.</summary>
    public int ToolCalls { get; set; }

    /// <summary>A mudança de nível 3 que a resposta mostra.</summary>
    public PendingAction? Proposal { get; set; }

    public IEnumerable<AssistantMessage> Messages => History.Concat(Added);

    /// <summary>
    /// A fala da pessoa e o contexto. No começo de um segmento, <paramref name="recent"/> vai junto.
    /// </summary>
    public void Begin(MessageDraft draft, Message[] recent)
    {
        Added.Add(new AssistantMessage
        {
            Id = draft.Id,
            ConversationId = ConversationId,
            Segment = Segment,
            From = MessageFrom.Person,
            Content = ModelRequest.PersonContent(draft.Text, recent),
            Reply = new ReplyBody { Text = draft.Text }.ToJson(),
        });
        Add(MessageFrom.System, Context);
    }

    /// <summary>O mesmo turno, ainda sem mensagens, em um segmento novo.</summary>
    public Turn InNewSegment() => new()
    {
        PatientId = PatientId,
        UserId = UserId,
        MessageId = MessageId,
        PersonText = PersonText,
        ConversationId = ConversationId,
        Attempt = Attempt,
        Segment = Segment + 1,
        SegmentKey = SegmentKey,
        History = [],
        Context = Context,
        Alert = Alert,
    };

    public AssistantMessage Add(MessageFrom from, string content)
    {
        var message = new AssistantMessage
        {
            ConversationId = ConversationId,
            Segment = Segment,
            From = from,
            Content = content,
        };
        Added.Add(message);
        return message;
    }

    /// <summary>Fecha o turno com a última mensagem, que é a que o front recebe.</summary>
    public AssistantMessage Answer(ReplyBody reply, AssistantMessage? message = null)
    {
        message ??= Add(MessageFrom.Assistant, JsonSerializer.Serialize(
            new[] { ModelRequest.TextBlock(reply.Text) }));
        reply = reply with
        {
            Saved = Saved.Count > 0 ? [.. Saved] : null,
            Action = ActionLine.Consulted(Sources),
        };
        message.Reply = (Alert is null ? reply : AssistantEmergency.Mark(reply, Alert)).ToJson();
        message.ReplyToId = MessageId;
        return message;
    }

    /// <summary>A recusa aparece na tela, mas nada do turno volta ao modelo.</summary>
    public AssistantMessage Refuse(string text)
    {
        Added.RemoveRange(1, Added.Count - 1);
        Added[0].Content = null;
        Sources.Clear();
        var reply = Answer(new() { Text = text });
        reply.Content = null;
        return reply;
    }
}
