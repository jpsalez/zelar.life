using Microsoft.EntityFrameworkCore;
using Zelar.Api.Data;
using Zelar.Api.Jobs;
using Zelar.Api.Modules.Emergency;

namespace Zelar.Api.Modules.Assistant;

/// <summary>A emergência que vale por uma mensagem e o texto fixo que a acompanha.</summary>
public record EmergencyAlert(Guid Id, string Notice);

/// <summary>
/// Os termos graves na conversa (contrato 7.1): o código abre a emergência antes de qualquer chamada ao modelo, pelo
/// mesmo caminho do botão. O modelo não a dispara nem a impede, e o texto da conversa não vai junto.
/// </summary>
public class AssistantEmergency(ZelarDbContext database, DeliveryBell bell, TimeProvider clock)
{
    private const string Reason = "Aviso pelo assistente";

    private const string CallForHelp = "Ligue 192 (SAMU): o app não chama socorro sozinho.";

    private const string Opened = $"Abri uma emergência no app. {CallForHelp} Se foi engano, toque em \"Foi engano\".";

    // Sem "Foi engano": a aberta pode ser o pedido de outra pessoa.
    private const string Joined = $"Já há uma emergência aberta: toquei o alarme de novo. {CallForHelp}";

    private const string StillOpen = $"A emergência continua aberta. {CallForHelp}";

    private const string AlreadyClosed =
        $"A emergência desta mensagem já foi encerrada e não abri outra. {CallForHelp} "
        + "Se precisar de ajuda agora, use o botão de emergência.";

    private const string Unanswered = "Não consegui responder ao resto da mensagem agora.";

    /// <returns>Nulo se a mensagem não mexe com a emergência.</returns>
    public async Task<EmergencyAlert?> RaiseAsync(Guid patientId, Guid userId, MessageDraft draft)
    {
        if (!EmergencyTerms.Matches(draft.Text) || await IsAnsweredAsync(patientId, userId, draft.Id))
        {
            return null;
        }

        // O id da mensagem faz o reenvio achar a mesma emergência. Não se cancela se o aparelho desistir.
        var now = clock.GetUtcNow();
        var (view, _) = await EmergencyRules.TriggerAsync(
            database, userId, patientId, new(draft.Id, EmergencySource.Assistant, now, Reason),
            deviceTime: null, now, ringOnce: true, CancellationToken.None);
        bell.Ring();
        // Só o reenvio chega a uma encerrada.
        var notice = view.Closed is not null ? AlreadyClosed
            : view.Id == draft.Id ? Opened
            : await database.Emergencies.AnyAsync(sent => sent.Id == draft.Id) ? Joined
            : StillOpen;
        database.ChangeTracker.Clear();
        return new(view.Id, notice);
    }

    /// <summary>Põe o cartão e o texto fixo na resposta.</summary>
    public static ReplyBody Mark(ReplyBody reply, EmergencyAlert alert) => reply with
    {
        Text = $"{alert.Notice}\n\n{reply.Text}",
        Emergency = new(alert.Id),
    };

    /// <summary>
    /// A resposta quando o assistente não pôde responder. Não é guardada: sem consentimento ou com outro turno em
    /// andamento, a conversa não recebe nada.
    /// </summary>
    public Message Alone(EmergencyAlert alert) => new()
    {
        Id = Guid.CreateVersion7(),
        From = MessageFrom.Assistant,
        CreatedAt = clock.GetUtcNow(),
        Text = $"{alert.Notice}\n\n{Unanswered}",
        Emergency = new(alert.Id),
    };

    /// <summary>A já respondida devolve a resposta guardada: reenviá-la não é um pedido novo.</summary>
    private Task<bool> IsAnsweredAsync(Guid patientId, Guid userId, Guid messageId) => (
        from message in database.AssistantMessages
        join conversation in database.Conversations on message.ConversationId equals conversation.Id
        where conversation.PatientId == patientId && conversation.UserId == userId
            && message.ReplyToId == messageId
        select message).AnyAsync();
}
