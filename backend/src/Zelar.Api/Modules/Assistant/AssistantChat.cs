namespace Zelar.Api.Modules.Assistant;

/// <summary>Uma mensagem da pessoa, do começo ao fim.</summary>
public class AssistantChat(
    TurnStore store, ToolLoop loop, AgentWrites writes, AssistantEmergency emergency, TimeProvider clock,
    ILogger<AssistantChat> logger)
{
    private const string SavedButUnfinished = "Gravei, mas não consegui terminar a resposta.";

    // Menor que o prazo de turno preso, para um turno vivo nunca ser dado como preso.
    private static readonly TimeSpan Deadline = TurnStore.StuckAfter - TimeSpan.FromSeconds(10);

    public async Task<Message> SendAsync(
        Guid patientId, Guid userId, MessageDraft draft, CancellationToken cancellationToken)
    {
        // Antes do consentimento, do limite e do modelo: nada disso impede a emergência.
        var alert = await emergency.RaiseAsync(patientId, userId, draft);
        try
        {
            return await RunTurnAsync(patientId, userId, draft, alert, cancellationToken);
        }
        catch (Exception exception) when (alert is not null)
        {
            logger.LogWarning(
                "Mensagem {MessageId}: emergência aberta, assistente sem resposta ({Error})", draft.Id,
                exception.GetType().Name);
            return emergency.Alone(alert);
        }
    }

    private async Task<Message> RunTurnAsync(
        Guid patientId, Guid userId, MessageDraft draft, EmergencyAlert? alert, CancellationToken cancellationToken)
    {
        var (turn, reply) = await store.OpenAsync(patientId, userId, draft, cancellationToken);
        if (turn is null)
        {
            return reply!;
        }

        turn.Alert = alert;

        // Aberto o turno, ele vai até o fim mesmo que o aparelho desista: o reenvio encontra a resposta.
        try
        {
            // Um turno que se perdeu depois de gravar não volta ao modelo, que poderia gravar de novo.
            var saved = await writes.CardsOfAsync(patientId, userId, draft.Id, CancellationToken.None);
            if (saved.Length > 0)
            {
                turn.Saved.AddRange(saved);
                turn.Answer(new() { Text = SavedButUnfinished });
            }
            else
            {
                turn = await AnswerAsync(turn, draft);
            }

            return await store.CloseAsync(turn, draft, CancellationToken.None);
        }
        catch
        {
            await store.FailAsync(turn);
            throw;
        }
    }

    /// <returns>O turno respondido, que é outro se o histórico não coube.</returns>
    private async Task<Turn> AnswerAsync(Turn turn, MessageDraft draft)
    {
        using var deadline = new CancellationTokenSource(Deadline, clock);
        var end = await loop.RunAsync(turn, deadline.Token);
        if (end == TurnEnd.ContextFull && turn.Saved.Count == 0)
        {
            turn = await store.RestartSegmentAsync(turn, draft, deadline.Token);
            end = await loop.RunAsync(turn, deadline.Token);
        }

        if (end == TurnEnd.Answered)
        {
            return turn;
        }

        if (turn.Saved.Count == 0)
        {
            throw AssistantErrors.Unavailable();
        }

        KeepUpToLastResult(turn);
        turn.Answer(new() { Text = SavedButUnfinished });
        return turn;
    }

    /// <summary>Um pedido de ferramenta sem resultado invalidaria o histórico.</summary>
    private static void KeepUpToLastResult(Turn turn)
    {
        var last = turn.Added.FindLastIndex(message => message.From == MessageFrom.Tool);
        turn.Added.RemoveRange(last + 1, turn.Added.Count - last - 1);
    }
}
