using System.Text.Json;
using Zelar.Api.Common;
using Zelar.Api.Data;
using Zelar.Api.Modules.Assistant;
using Zelar.Api.Modules.Team;

namespace Zelar.Api.Modules.Reports;

/// <summary>
/// A geração pela tela. Com texto por IA são dois passos, cada um com o paciente travado, e a chamada ao modelo entre
/// eles, sem transação (contrato 9.3).
/// </summary>
public class ReportGeneration(
    ZelarDbContext database, ReportWriter writer, TurnStore turns, ReportLimiter limiter, TimeProvider clock)
{
    /// <param name="TimeZone">Nulo quando o relatório já está gravado.</param>
    private record Prepared(Report Report, Role[] Roles, string? TimeZone = null);

    public async Task<Report> CreateAsync(
        Guid userId, Guid patientId, ReportDraft draft, CancellationToken cancellationToken)
    {
        using var generating = limiter.Start(draft.Id);
        var (report, roles, timeZone) = await PrepareAsync(userId, patientId, draft, cancellationToken);
        if (timeZone is null)
        {
            return report;
        }

        await turns.CountPaidCallAsync(patientId, userId, Permission.GenerateReport, cancellationToken);
        var narrative = await writer.WriteAsync(report, timeZone, cancellationToken);
        return await SaveAsync(userId, report, roles, narrative, cancellationToken);
    }

    /// <summary>Grava o que sai só com os dados; o que vai ter texto volta sem gravar.</summary>
    private async Task<Prepared> PrepareAsync(
        Guid userId, Guid patientId, ReportDraft draft, CancellationToken cancellationToken)
    {
        await using var transaction = await database.Database.BeginTransactionAsync(cancellationToken);
        var patient = await PatientAccess.LockAsync(
            database, userId, patientId, Permission.GenerateReport, cancellationToken);
        if (await ReportRules.FindSentAsync(database, userId, patientId, draft.Id, cancellationToken) is { } sent)
        {
            return new(sent, []);
        }

        // Só aqui: esperar uma geração em curso ou reenviar o que já foi gravado não gasta o limite.
        limiter.Take(userId);
        var (report, roles) = await ReportRules.BuildAsync(
            database, userId, patient, draft, clock.GetUtcNow(), cancellationToken);
        if (!draft.WithoutAi && await AllowsAiAsync(patientId, cancellationToken))
        {
            return new(report, roles, patient.TimeZone);
        }

        await ReportRules.SaveAsync(database, report, cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return new(report, roles);
    }

    private async Task<Report> SaveAsync(
        Guid userId, Report report, Role[] roles, Narrative narrative, CancellationToken cancellationToken)
    {
        await using var transaction = await database.Database.BeginTransactionAsync(cancellationToken);
        await PatientAccess.LockAsync(
            database, userId, report.PatientId, Permission.GenerateReport, cancellationToken);
        if (await ReportRules.FindSentAsync(
            database, userId, report.PatientId, report.Id, cancellationToken) is { } sent)
        {
            return sent;
        }

        // O que o relatório leu dependia dos papéis de antes da chamada.
        var current = await PatientAccess.RolesAsync(database, userId, report.PatientId, cancellationToken);
        if (!current.ToHashSet().SetEquals(roles))
        {
            throw new ApiError(409, "conflict", "Seu acesso mudou. Gere o relatório de novo.");
        }

        // Retirado o consentimento durante a chamada, o texto é jogado fora.
        if (await AllowsAiAsync(report.PatientId, cancellationToken))
        {
            Apply(report, narrative);
        }

        await ReportRules.SaveAsync(database, report, cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return report;
    }

    private async Task<bool> AllowsAiAsync(Guid patientId, CancellationToken cancellationToken) =>
        await PatientAccess.FindConsentAsync(database, patientId, cancellationToken) is { AiProcessing: true };

    private static void Apply(Report report, Narrative narrative)
    {
        report.Blocks =
        [
            .. report.Blocks.Select(block => narrative.Sentences.TryGetValue(block.Key, out var sentences)
                ? block with { Sentences = sentences }
                : block),
        ];
        report.WithoutAi = false;
        report.AiDraft = JsonSerializer.Serialize(narrative.Draft, ApiJson.Options);
        report.KnowledgeVersion = ReportKnowledge.Version;
        report.Model = narrative.Model;
    }
}
