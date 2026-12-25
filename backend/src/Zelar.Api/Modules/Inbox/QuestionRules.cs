using Microsoft.EntityFrameworkCore;
using Zelar.Api.Common;
using Zelar.Api.Data;
using Zelar.Api.Modules.Assistant;
using Zelar.Api.Modules.Records;
using Zelar.Api.Modules.Team;

namespace Zelar.Api.Modules.Inbox;

public record QuestionRequest(Guid Id, string Text);

public record AnswerRequest(string Text);

public record QuestionAnswer(string Text, string By, DateTimeOffset At);

public record QuestionResponse(
    Guid Id, Guid PatientId, string Text, string By, DateTimeOffset CreatedAt, QuestionAnswer? Answer);

/// <summary>Dúvidas: qualquer membro pergunta, só o responsável responde, uma vez (contrato 2.2).</summary>
public static class QuestionRules
{
    private const int MaxTextLength = 2000;

    /// <returns><c>Created</c> é falso no reenvio do mesmo id.</returns>
    public static async Task<(QuestionResponse Question, bool Created)> AskAsync(
        ZelarDbContext database, Guid userId, Guid patientId, QuestionRequest request, DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        var text = Check(request.Text);
        if (request.Id == Guid.Empty)
        {
            throw RecordRules.Invalid();
        }

        await using var transaction = await database.BeginOrJoinAsync(cancellationToken);
        await PatientAccess.LockAsync(database, userId, patientId, Permission.View, cancellationToken);
        if (await database.Questions.SingleOrDefaultAsync(entity => entity.Id == request.Id, cancellationToken)
            is { } existing)
        {
            return existing.PatientId == patientId && existing.AuthorUserId == userId
                ? (await ResponseAsync(database, existing, cancellationToken), false)
                : throw ClientIds.InUse();
        }

        await PatientAccess.RequireConsentAsync(database, patientId, cancellationToken);
        var question = new Question
        {
            Id = request.Id,
            PatientId = patientId,
            AuthorUserId = userId,
            Text = text,
            CreatedAt = now,
        };
        database.Add(question);
        database.AddAudit(patientId, userId, "create", nameof(Question), question.Id, now);
        await Notifier.QuestionAskedAsync(database, question, cancellationToken);
        await MarkSuggestionSentAsync(database, question, cancellationToken);
        await database.SaveNewAsync("PK_Questions", cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return (await ResponseAsync(database, question, cancellationToken), true);
    }

    /// <summary>
    /// "Sugerir ao responsável" envia a dúvida com o id da resposta do assistente: o cartão dela não pode voltar a
    /// oferecer o envio.
    /// </summary>
    private static async Task MarkSuggestionSentAsync(
        ZelarDbContext database, Question question, CancellationToken cancellationToken)
    {
        var reply = await (
            from message in database.AssistantMessages
            join conversation in database.Conversations on message.ConversationId equals conversation.Id
            where message.Id == question.Id && message.Reply != null
                && conversation.PatientId == question.PatientId && conversation.UserId == question.AuthorUserId
            select message).SingleOrDefaultAsync(cancellationToken);
        if (reply is not null
            && ReplyBody.Parse(reply.Reply!) is { Kind: ReplyKind.NoPermission, Resolved: null } card)
        {
            reply.Reply = (card with { Resolved = ProposalAnswers.Sent }).ToJson();
        }
    }

    public static async Task<QuestionResponse> AnswerAsync(
        ZelarDbContext database, Guid userId, Guid patientId, Guid questionId, string? answer, DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        var text = Check(answer);
        await using var transaction = await database.BeginOrJoinAsync(cancellationToken);
        await PatientAccess.LockAsync(database, userId, patientId, Permission.Edit, cancellationToken);
        var question = await database.Questions.SingleOrDefaultAsync(
            entity => entity.Id == questionId && entity.PatientId == patientId, cancellationToken)
            ?? throw ApiError.NotFound();
        if (question.AnsweredAt is not null)
        {
            return question.AnsweredByUserId == userId && question.AnswerText == text
                ? await ResponseAsync(database, question, cancellationToken)
                : throw new ApiError(409, "question_already_answered", "Esta dúvida já foi respondida.");
        }

        await PatientAccess.RequireConsentAsync(database, patientId, cancellationToken);
        question.AnswerText = text;
        question.AnsweredByUserId = userId;
        question.AnsweredAt = now;
        database.AddAudit(patientId, userId, "answer", nameof(Question), question.Id, now);
        await Notifier.QuestionAnsweredAsync(database, question, cancellationToken);
        await database.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return await ResponseAsync(database, question, cancellationToken);
    }

    /// <summary>O responsável vê todas; os demais, as próprias.</summary>
    public static async Task<QuestionResponse[]> ListAsync(
        ZelarDbContext database, Guid userId, Guid patientId, CancellationToken cancellationToken)
    {
        var roles = await PatientAccess.RolesAsync(database, userId, patientId, cancellationToken);
        var seesAll = roles.Contains(Role.Responsible);
        return await ReadAsync(
            database,
            database.Questions.Where(question => question.PatientId == patientId
                && (seesAll || question.AuthorUserId == userId)),
            cancellationToken);
    }

    public static Task<QuestionResponse[]> ExportAsync(
        ZelarDbContext database, Guid patientId, CancellationToken cancellationToken) =>
        ReadAsync(
            database, database.Questions.Where(question => question.PatientId == patientId), cancellationToken);

    private static async Task<QuestionResponse> ResponseAsync(
        ZelarDbContext database, Question question, CancellationToken cancellationToken) =>
        (await ReadAsync(
            database, database.Questions.Where(entity => entity.Id == question.Id), cancellationToken))[0];

    private static async Task<QuestionResponse[]> ReadAsync(
        ZelarDbContext database, IQueryable<Question> questions, CancellationToken cancellationToken)
    {
        var rows = await (
            from question in questions
            join author in database.Users on question.AuthorUserId equals author.Id
            join user in database.Users on question.AnsweredByUserId equals (Guid?)user.Id into answerers
            from answerer in answerers.DefaultIfEmpty()
            orderby question.CreatedAt, question.Id
            select new { question, author.Name, AnsweredBy = answerer == null ? null : answerer.Name })
            .ToListAsync(cancellationToken);
        return
        [
            .. rows.Select(row => new QuestionResponse(
                row.question.Id, row.question.PatientId, row.question.Text, row.Name, row.question.CreatedAt,
                row.question.AnsweredAt is { } at
                    ? new(row.question.AnswerText!, row.AnsweredBy!, at)
                    : null)),
        ];
    }

    private static string Check(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            throw RecordRules.Invalid("Escreva o texto.");
        }

        RecordRules.CheckLength(text, MaxTextLength);
        return text.Trim();
    }
}
