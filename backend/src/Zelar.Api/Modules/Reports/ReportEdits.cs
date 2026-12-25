using Microsoft.EntityFrameworkCore;
using Zelar.Api.Common;
using Zelar.Api.Data;
using Zelar.Api.Modules.Records;

namespace Zelar.Api.Modules.Reports;

/// <summary>O que uma pessoa muda num relatório: as perguntas ao médico e os relatos marcados.</summary>
public static class ReportEdits
{
    private const int MaxQuestions = 20;
    private const int MaxQuestionLength = 300;

    public static Task<ReportResponse> SetQuestionsAsync(
        ZelarDbContext database, Guid userId, Guid reportId, QuestionsRequest request, DateTimeOffset now,
        CancellationToken cancellationToken) =>
        EditAsync(database, userId, reportId, request.Version, now, async report =>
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

    /// <summary>Os marcados entram como citação, na ordem do fato, sem reescrever (contrato 9.3a).</summary>
    public static Task<ReportResponse> SetAccountsAsync(
        ZelarDbContext database, Guid userId, Guid reportId, ReportAccountsRequest request, DateTimeOffset now,
        CancellationToken cancellationToken) =>
        EditAsync(database, userId, reportId, request.Version, now, async report =>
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
        ZelarDbContext database, Guid userId, Guid reportId, uint version, DateTimeOffset now,
        Func<Report, Task<object?>> change, CancellationToken cancellationToken)
    {
        await using var transaction = await database.Database.BeginTransactionAsync(cancellationToken);
        var patientId = await database.Reports.Where(report => report.Id == reportId)
            .Select(report => (Guid?)report.PatientId)
            .SingleOrDefaultAsync(cancellationToken) ?? throw ApiError.NotFound();
        await PatientAccess.LockAsync(database, userId, patientId, Permission.View, cancellationToken);
        var report = await ReportQueries.FindAsync(database, userId, reportId, cancellationToken);
        var before = await ReportQueries.ResponseAsync(database, report, cancellationToken);
        // Repetir o mesmo pedido não muda nada, mesmo com a versão de antes.
        if (await change(report) is not { } audited)
        {
            return before;
        }

        if (report.Version != version)
        {
            throw new ApiError(409, "conflict", "Alguém alterou isto antes de você.", before);
        }

        database.AddAudit(patientId, userId, "update", nameof(Report), report.Id, now, after: audited);
        await database.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return await ReportQueries.ResponseAsync(database, report, cancellationToken);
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
