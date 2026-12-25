using Microsoft.EntityFrameworkCore;
using Zelar.Api.Common;
using Zelar.Api.Data;
using Zelar.Api.Modules.Patients;
using Zelar.Api.Modules.Records;
using Zelar.Api.Modules.Team;

namespace Zelar.Api.Modules.Reports;

/// <summary>A geração do relatório, pela tela ou pela proposta confirmada do assistente.</summary>
public static class ReportRules
{
    private const int MaxDays = 90;
    private const int MinDaysWithRecords = 3;

    public static async Task<Report> CreateAsync(
        ZelarDbContext database, Guid userId, Guid patientId, ReportDraft draft, DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        await using var transaction = await database.BeginOrJoinAsync(cancellationToken);
        // Travado, o que o relatório lê é do mesmo momento.
        var patient = await PatientAccess.LockAsync(
            database, userId, patientId, Permission.GenerateReport, cancellationToken);
        if (draft.Id is { } id && await ExistingAsync(database, userId, patientId, id, cancellationToken) is { } sent)
        {
            return sent;
        }

        CheckPeriod(draft, PatientTime.ToDate(now, patient.TimeZone));
        var period = ReportPeriod.Of(draft.From, draft.To, patient.TimeZone);
        var data = await ReportData.LoadAsync(database, patient, userId, period, now, cancellationToken);
        var book = new SourceBook(data);
        var blocks = await ReportBuilder.BuildAsync(draft.Type, data, book, cancellationToken);
        var incomplete = CheckRecords(data, book, draft.AllowIncomplete);
        await CheckAiAsync(database, patientId, draft.WithoutAi, cancellationToken);
        var report = new Report
        {
            Id = draft.Id ?? Guid.CreateVersion7(),
            PatientId = patientId,
            Type = draft.Type,
            From = draft.From,
            To = draft.To,
            CreatedByUserId = userId,
            ByResponsible = data.Roles.Contains(Role.Responsible),
            CreatedAt = now,
            ExpiresAt = now.AddMonths(12),
            Header = Header(patient, PatientTime.ToDate(now, patient.TimeZone)),
            Blocks = blocks,
            Sources = book.Sources,
            WithoutAi = true,
            Incomplete = incomplete,
        };
        database.Add(report);
        database.AddAudit(
            patientId, userId, "create", nameof(Report), report.Id, now,
            after: new { report.Type, report.From, report.To, report.WithoutAi });
        await database.SaveNewAsync("PK_Reports", cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return report;
    }

    /// <summary>O reenvio devolve o que já foi gerado, se a pessoa ainda o alcança.</summary>
    private static async Task<Report?> ExistingAsync(
        ZelarDbContext database, Guid userId, Guid patientId, Guid reportId, CancellationToken cancellationToken)
    {
        var existing = await database.Reports.AsNoTracking()
            .Where(report => report.Id == reportId)
            .Select(report => new { report.PatientId, report.CreatedByUserId })
            .SingleOrDefaultAsync(cancellationToken);
        if (existing is null)
        {
            return null;
        }

        return existing.PatientId == patientId && existing.CreatedByUserId == userId
            ? await ReportQueries.FindAsync(database, userId, reportId, cancellationToken)
            : throw ClientIds.InUse();
    }

    private static void CheckPeriod(ReportDraft draft, DateOnly today)
    {
        var days = draft.To.DayNumber - draft.From.DayNumber + 1;
        if (days is < 1 or > MaxDays || draft.To > today || !RecordRules.IsSupported(draft.From.Year))
        {
            throw RecordRules.Invalid($"Escolha um período de até {MaxDays} dias, sem data futura.");
        }
    }

    /// <returns>Se sai incompleto.</returns>
    private static bool CheckRecords(ReportData data, SourceBook book, bool allowIncomplete)
    {
        if (book.Days.Count == 0)
        {
            throw new ApiError(409, "no_records", "Nada registrado neste período.");
        }

        // Ocorrência é rara: o período bem anotado conta pelos registros de qualquer tipo.
        var incomplete = book.Days.Union(data.Records.Select(data.DayOf)).Count() < MinDaysWithRecords;
        return !incomplete || allowIncomplete
            ? incomplete
            : throw new ApiError(409, "few_records", "Há poucos registros neste período.");
    }

    /// <summary>O texto por IA chega na 6.2: até lá, quem o pede e o consentiu recebe "indisponível".</summary>
    private static async Task CheckAiAsync(
        ZelarDbContext database, Guid patientId, bool withoutAi, CancellationToken cancellationToken)
    {
        if (!withoutAi
            && await PatientAccess.FindConsentAsync(database, patientId, cancellationToken) is { AiProcessing: true })
        {
            throw new ApiError(503, "ai_unavailable", "O texto por IA não está disponível agora.");
        }
    }

    private static ReportHeader Header(Patient patient, DateOnly today)
    {
        var age = today.Year - patient.BirthDate.Year;
        if (patient.BirthDate.AddYears(age) > today)
        {
            age--;
        }

        return new(patient.FullName, age, patient.Conditions, patient.Allergies);
    }
}
