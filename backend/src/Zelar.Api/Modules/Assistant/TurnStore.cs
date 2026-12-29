using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Pgvector;
using Zelar.Api.Common;
using Zelar.Api.Data;
using Zelar.Api.Modules.Patients;
using Zelar.Api.Modules.Shifts;
using Zelar.Api.Modules.Team;

namespace Zelar.Api.Modules.Assistant;

/// <summary>As duas transações de um turno: a que o abre e a que o grava. Ambas com o paciente travado.</summary>
public partial class TurnStore(
    ZelarDbContext database, AssistantTools tools, KnowledgeSearch knowledge, IEmbedder embedder,
    IOptions<AiOptions> options, TimeProvider clock)
{
    public static readonly TimeSpan StuckAfter = TimeSpan.FromMinutes(3);
    private const int MaxSegmentTokens = 60_000;
    private const int RecentMessages = 6;

    /// <returns>O turno a executar ou, se a mensagem já foi respondida, a resposta.</returns>
    public async Task<(Turn? Turn, Message? Reply)> OpenAsync(
        Guid patientId, Guid userId, MessageDraft draft, CancellationToken cancellationToken)
    {
        // Antes da trava do paciente: o serviço de vetores pode demorar.
        var meaning = await embedder.EmbedQuestionAsync(draft.Text, cancellationToken);
        await using var transaction = await database.Database.BeginTransactionAsync(cancellationToken);
        var patient = await PatientAccess.LockAsync(
            database, userId, patientId, Permission.UseAssistant, cancellationToken);
        await PatientAccess.RequireAiConsentAsync(database, patientId, cancellationToken);
        var now = clock.GetUtcNow();
        var conversation = await ConversationAsync(patientId, userId, now, cancellationToken);
        if (await ReplyToAsync(conversation.Id, draft.Id, cancellationToken) is { } reply)
        {
            return (null, reply);
        }

        if (draft.ChoiceOf is { } choiceId)
        {
            await RequireChoiceAsync(conversation.Id, choiceId, cancellationToken);
        }

        var attempt = await LockTurnAsync(conversation, draft.Id, now, cancellationToken);
        await database.SaveNewAsync("PK_AssistantTurns", cancellationToken);
        var turn = await PrepareAsync(
            patient, conversation, draft, meaning, attempt, now, cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        database.ChangeTracker.Clear();
        return (turn, null);
    }

    /// <summary>Grava o turno inteiro de uma vez.</summary>
    public async Task<Message> CloseAsync(
        Turn turn, MessageDraft draft, CancellationToken cancellationToken)
    {
        await using var transaction = await database.Database.BeginTransactionAsync(cancellationToken);
        await PatientAccess.LockAsync(
            database, turn.UserId, turn.PatientId, Permission.UseAssistant, cancellationToken);
        await PatientAccess.RequireAiConsentAsync(database, turn.PatientId, cancellationToken);
        var stored = await database.AssistantTurns.SingleAsync(
            entity => entity.MessageId == turn.MessageId, cancellationToken);
        // Dado como preso: outro turno já pode ter continuado o histórico sem este.
        if (stored.Status != TurnStatus.Processing || stored.Attempts != turn.Attempt)
        {
            throw AssistantErrors.Unavailable();
        }

        var conversation = await database.Conversations.SingleAsync(
            entity => entity.Id == turn.ConversationId, cancellationToken);
        if (turn.Added.Any(message => message.Content is not null))
        {
            (conversation.Segment, conversation.SegmentKey) = (turn.Segment, turn.SegmentKey);
        }

        var seq = await database.AssistantMessages
            .Where(message => message.ConversationId == turn.ConversationId)
            .MaxAsync(message => (long?)message.Seq, cancellationToken) ?? 0;
        var now = clock.GetUtcNow();
        foreach (var message in turn.Added)
        {
            message.Seq = ++seq;
            message.CreatedAt = message.From == MessageFrom.Person ? stored.StartedAt : now;
            database.Add(message);
        }

        if (turn.Proposal is not null)
        {
            database.Add(turn.Proposal);
        }

        if (draft.ChoiceOf is { } choiceId)
        {
            await ResolveChoiceAsync(choiceId, draft.Text, cancellationToken);
        }

        stored.Status = TurnStatus.Done;
        await database.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return Message.Of(turn.Added[^1]);
    }

    public async Task FailAsync(Turn turn)
    {
        database.ChangeTracker.Clear();
        await database.AssistantTurns
            .Where(entity => entity.MessageId == turn.MessageId && entity.Attempts == turn.Attempt
                && entity.Status == TurnStatus.Processing)
            .ExecuteUpdateAsync(set => set.SetProperty(entity => entity.Status, TurnStatus.Failed));
    }

    /// <summary>O mesmo turno em um segmento novo, para quando o histórico não cabe mais.</summary>
    public async Task<Turn> RestartSegmentAsync(
        Turn turn, MessageDraft draft, CancellationToken cancellationToken)
    {
        var next = turn.InNewSegment();
        next.Begin(draft, await RecentAsync(turn.ConversationId, cancellationToken));
        return next;
    }

    private async Task<Conversation> ConversationAsync(
        Guid patientId, Guid userId, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var conversation = await database.Conversations.SingleOrDefaultAsync(
            entity => entity.PatientId == patientId && entity.UserId == userId, cancellationToken);
        if (conversation is null)
        {
            conversation = new() { PatientId = patientId, UserId = userId, CreatedAt = now };
            database.Add(conversation);
        }

        return conversation;
    }

    private async Task<Message?> ReplyToAsync(
        Guid conversationId, Guid messageId, CancellationToken cancellationToken)
    {
        var existing = await database.AssistantMessages.AsNoTracking()
            .Where(message => message.ReplyToId == messageId || message.Id == messageId)
            .ToListAsync(cancellationToken);
        if (existing.Count == 0)
        {
            return null;
        }

        var reply = existing.SingleOrDefault(message => message.ReplyToId == messageId);
        return reply?.ConversationId == conversationId ? Message.Of(reply) : throw ClientIds.InUse();
    }

    private async Task RequireChoiceAsync(
        Guid conversationId, Guid choiceId, CancellationToken cancellationToken)
    {
        var message = await database.AssistantMessages.AsNoTracking().SingleOrDefaultAsync(
            entity => entity.Id == choiceId && entity.ConversationId == conversationId && entity.Reply != null,
            cancellationToken);
        if (message is null || Message.Of(message).Kind != ReplyKind.Choice)
        {
            throw new ApiError(400, "validation", "Confira os dados enviados.");
        }
    }

    /// <summary>A primeira resposta é a que fica marcada.</summary>
    private async Task ResolveChoiceAsync(Guid choiceId, string answer, CancellationToken cancellationToken)
    {
        var message = await database.AssistantMessages.SingleAsync(
            entity => entity.Id == choiceId, cancellationToken);
        var reply = ReplyBody.Parse(message.Reply!);
        message.Reply = (reply with { Resolved = reply.Resolved ?? answer }).ToJson();
    }

    /// <summary>Um turno por vez, dentro do limite diário.</summary>
    private async Task<int> LockTurnAsync(
        Conversation conversation, Guid messageId, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var turns = await database.AssistantTurns
            .Where(turn => turn.MessageId == messageId
                || (turn.ConversationId == conversation.Id && turn.Status == TurnStatus.Processing))
            .ToListAsync(cancellationToken);
        foreach (var stuck in turns.Where(
            turn => turn.Status == TurnStatus.Processing && turn.StartedAt < now - StuckAfter))
        {
            stuck.Status = TurnStatus.Failed;
        }

        if (turns.Any(turn => turn.Status == TurnStatus.Processing))
        {
            throw AssistantErrors.Busy();
        }

        await RequireWithinDailyLimitAsync(conversation.UserId, now, cancellationToken);

        // Grava a liberação do preso antes, porque só um turno da conversa pode estar em andamento.
        await database.SaveChangesAsync(cancellationToken);
        var current = turns.SingleOrDefault(turn => turn.MessageId == messageId);
        if (current is null)
        {
            current = new() { MessageId = messageId, ConversationId = conversation.Id };
            database.Add(current);
        }
        else if (current.ConversationId != conversation.Id)
        {
            throw ClientIds.InUse();
        }

        current.Status = TurnStatus.Processing;
        current.StartedAt = now;
        return ++current.Attempts;
    }

    private async Task<Turn> PrepareAsync(
        Patient patient, Conversation conversation, MessageDraft draft, Vector? meaning, int attempt,
        DateTimeOffset now, CancellationToken cancellationToken)
    {
        var userId = conversation.UserId;
        var roles = await PatientAccess.RolesAsync(database, userId, patient.Id, cancellationToken);
        var (segment, key, history) = await SegmentAsync(patient, conversation, roles, now, cancellationToken);
        var name = await database.Users.Where(user => user.Id == userId)
            .Select(user => user.Name)
            .SingleAsync(cancellationToken);
        var onShift = await ShiftRules.IsOnShiftAsync(database, userId, patient.Id, now, cancellationToken);
        var turn = new Turn
        {
            PatientId = patient.Id,
            UserId = userId,
            MessageId = draft.Id,
            PersonText = draft.Text,
            ConversationId = conversation.Id,
            Attempt = attempt,
            Segment = segment,
            SegmentKey = key,
            History = history,
            Context = ModelRequest.Context(
                now, patient.TimeZone, patient.Nickname, name, roles, onShift,
                await AssistantQueries.ProposalsAsync(
                    database, conversation.Id, now, cancellationToken),
                await knowledge.FactsForMessageAsync(patient.Id, draft.Text, meaning, cancellationToken),
                draft.Screen),
        };
        var startsSegment = segment != conversation.Segment;
        turn.Begin(draft, startsSegment ? await RecentAsync(conversation.Id, cancellationToken) : []);
        return turn;
    }

    /// <summary>Continua o segmento atual ou, se algo mudou ou ele cresceu demais, começa outro.</summary>
    private async Task<(int Segment, string Key, AssistantMessage[] History)> SegmentAsync(
        Patient patient, Conversation conversation, Role[] roles, DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        var key = string.Join('|',
            PatientTime.ToDate(now, patient.TimeZone).ToString("O"), string.Join(',', roles.Order()),
            options.Value.Model, tools.Fingerprint(ModelRequest.Instructions));
        var history = await database.AssistantMessages.AsNoTracking()
            .Where(message => message.ConversationId == conversation.Id && message.Segment == conversation.Segment
                && message.Content != null)
            .OrderBy(message => message.Seq)
            .ToArrayAsync(cancellationToken);
        var last = history.LastOrDefault(message => message.Model is not null);
        var startsSegment = conversation.SegmentKey != key
            || last?.InputTokens + last?.CacheReadTokens + last?.CacheWriteTokens > MaxSegmentTokens;
        return startsSegment ? (conversation.Segment + 1, key, []) : (conversation.Segment, key, history);
    }

    /// <summary>As últimas da tela, menos as recusadas, que não voltam ao modelo.</summary>
    private async Task<Message[]> RecentAsync(Guid conversationId, CancellationToken cancellationToken)
    {
        var messages = await database.AssistantMessages.AsNoTracking()
            .Where(message => message.ConversationId == conversationId && message.Reply != null
                && message.Content != null)
            .OrderByDescending(message => message.Seq)
            .Take(RecentMessages)
            .ToListAsync(cancellationToken);
        return [.. messages.AsEnumerable().Reverse().Select(Message.Of)];
    }
}
