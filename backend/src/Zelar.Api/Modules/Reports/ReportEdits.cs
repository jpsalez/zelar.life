using Microsoft.EntityFrameworkCore;
using Zelar.Api.Common;
using Zelar.Api.Data;
using Zelar.Api.Modules.Records;

namespace Zelar.Api.Modules.Reports;

/// <summary>O que uma pessoa muda num relatório: frases, perguntas ao médico e relatos marcados.</summary>
public static class ReportEdits
{
    private const int MaxQuestions = 20;
    private const int MaxQuestionLength = 300;

    public static Task<ReportResponse> SetQuestionsAsync(
        ZelarDbContext database, ReportResponses responses, Guid userId, Guid reportId, QuestionsRequest request,
        DateTimeOffset now, CancellationToken cancellationToken) =>
        EditAsync(database, responses, userId, reportId, request.Version, now, async report =>
        {
            if (report.Type != ReportType.Doctor)
            {
                throw RecordRules.Invalid("Só o relatório para o médico leva perguntas.");
            }

            var questions = Read(request.Questions);
            if (report.Questions.SequenceEqual(questions))
            {
                return null;
            }

            await PatientAccess.RequireConsentAsync(database, report.PatientId, cancellationToken);
            report.Questions = questions;
            return new { questions = questions.Length };
        }, cancellationToken);

    /// <summary>
    /// Editar ou tirar uma frase do agente. O texto da pessoa não passa pelos filtros dele, e o do agente fica em
    /// <see cref="Report.AiDraft"/> como veio.
    /// </summary>
    public static Task<ReportResponse> SetSentenceAsync(
        ZelarDbContext database, ReportResponses responses, Guid userId, Guid reportId, Guid sentenceId,
        SentenceRequest request, DateTimeOffset now, CancellationToken cancellationToken) =>
        EditAsync(database, responses, userId, reportId, request.Version, now, async report =>
        {
            var current = report.Blocks.SelectMany(block => block.Sentences)
                .SingleOrDefault(sentence => sentence.Id == sentenceId) ?? throw ApiError.NotFound();
            var text = ReadSentence(request) ?? current.Text;
            var removed = request.Removed ?? current.Removed;
            if (text == current.Text && removed == current.Removed)
            {
                return null;
            }

            await PatientAccess.RequireConsentAsync(database, report.PatientId, cancellationToken);
            var changed = current with { Removed = removed };
            if (text != current.Text)
            {
                changed = changed with
                {
                    Text = text,
                    OriginalText = current.OriginalText ?? current.Text,
                    EditedBy = await database.Users.Where(user => user.Id == userId)
                        .Select(user => user.Name).SingleAsync(cancellationToken),
                    EditedAt = now,
                };
            }

            report.Blocks =
            [
                .. report.Blocks.Select(block => block with
                {
                    Sentences = [.. block.Sentences.Select(sentence => sentence.Id == sentenceId ? changed : sentence)],
                }),
            ];
            return new { sentenceId, edited = text != current.Text, removed };
        }, cancellationToken);

    private static string? ReadSentence(SentenceRequest request)
    {
        if (request.Text is null)
        {
            return request.Removed is null ? throw RecordRules.Invalid() : null;
        }

        var text = request.Text.Trim();
        RecordRules.CheckLength(text, SentenceFilter.MaxLength);
        return text.Length > 0 ? text : throw RecordRules.Invalid("Escreva a frase ou tire-a.");
    }

    /// <summary>Os marcados entram como citação, na ordem do fato, sem reescrever (contrato 9.3a).</summary>
    public static Task<ReportResponse> SetAccountsAsync(
        ZelarDbContext database, ReportResponses responses, Guid userId, Guid reportId,
        ReportAccountsRequest request, DateTimeOffset now, CancellationToken cancellationToken) =>
        EditAsync(database, responses, userId, reportId, request.Version, now, async report =>
        {
            var selectable = await ReportQueries.SelectableAccountsAsync(database, report, cancellationToken);
            var wanted = request.AccountIds.ToHashSet();
            var chosen = selectable.Where(account => wanted.Contains(account.Id)).ToArray();
            if (chosen.Length != wanted.Count)
            {
                throw ApiError.NotFound();
            }

            Guid[] ids = [.. chosen.Select(account => account.Id)];
            if (report.AccountIds.SequenceEqual(ids))
            {
                return null;
            }

            ReportQuotes.Mark(report, chosen);
            return new { accountIds = ids };
        }, cancellationToken);

    /// <param name="change">Devolve o que vai à auditoria, ou nulo se o relatório já estava assim.</param>
    private static async Task<ReportResponse> EditAsync(
        ZelarDbContext database, ReportResponses responses, Guid userId, Guid reportId, uint version,
        DateTimeOffset now, Func<Report, Task<object?>> change, CancellationToken cancellationToken)
    {
        await using var transaction = await database.Database.BeginTransactionAsync(cancellationToken);
        var (report, _) = await ReportQueries.LockAsync(database, userId, reportId, cancellationToken);
        var before = await responses.OfAsync(report, cancellationToken);
        // Repetir o mesmo pedido não muda nada, mesmo com a versão de antes.
        if (await change(report) is not { } audited)
        {
            return before;
        }

        if (report.Version != version)
        {
            throw new ApiError(409, "conflict", "Alguém alterou isto antes de você.", before);
        }

        // Mudou depois de conferido: é preciso conferir de novo (spec 07), e o link não mostra o que mudou.
        (report.ReviewedByUserId, report.ReviewedAt, report.Snapshot) = (null, null, null);
        await ReportLinks.RevokeOfReportAsync(database, report, userId, now, cancellationToken);
        database.AddAudit(report.PatientId, userId, "update", nameof(Report), report.Id, now, after: audited);
        await database.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return await responses.OfAsync(report, cancellationToken);
    }

    private static string[] Read(string[] questions)
    {
        if (questions.Length > MaxQuestions || questions.Any(string.IsNullOrWhiteSpace))
        {
            throw RecordRules.Invalid($"Escreva até {MaxQuestions} perguntas.");
        }

        string[] trimmed = [.. questions.Select(question => question.Trim())];
        foreach (var question in trimmed)
        {
            RecordRules.CheckLength(question, MaxQuestionLength);
        }

        return trimmed;
    }
}
