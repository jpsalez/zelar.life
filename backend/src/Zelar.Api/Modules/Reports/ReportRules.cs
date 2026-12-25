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

    /// <summary>Só com os dados, numa transação só (a da proposta confirmada).</summary>
    public static async Task<Report> CreateAsync(
        ZelarDbContext database, Guid userId, Guid patientId, ReportDraft draft, DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        await using var transaction = await database.BeginOrJoinAsync(cancellationToken);
        var patient = await PatientAccess.LockAsync(
            database, userId, patientId, Permission.GenerateReport, cancellationToken);
        if (await FindSentAsync(database, userId, patientId, draft.Id, cancellationToken) is { } sent)
        {
            return sent;
        }

        var (report, _) = await BuildAsync(database, userId, patient, draft, now, cancellationToken);
        await SaveAsync(database, report, cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return report;
    }

    /// <summary>O reenvio devolve o que já foi gerado, se a pessoa ainda o alcança.</summary>
    public static async Task<Report?> FindSentAsync(
        ZelarDbContext database, Guid userId, Guid patientId, Guid? reportId, CancellationToken cancellationToken)
    {
        var existing = await database.Reports.AsNoTracking()
            .Where(report => report.Id == reportId)
            .Select(report => new { report.Id, report.PatientId, report.CreatedByUserId })
            .SingleOrDefaultAsync(cancellationToken);
        if (existing is null)
        {
            return null;
        }

        return existing.PatientId == patientId && existing.CreatedByUserId == userId
            ? await ReportQueries.FindAsync(database, userId, existing.Id, cancellationToken)
            : throw ClientIds.InUse();
    }

    /// <summary>Monta o relatório só com os dados, sem gravar. Travado, o que ele lê é do mesmo momento.</summary>
    /// <returns>Também os papéis de quem gera, que decidiram o que ele leu.</returns>
    public static async Task<(Report Report, Role[] Roles)> BuildAsync(
        ZelarDbContext database, Guid userId, Patient patient, ReportDraft draft, DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        CheckPeriod(draft, PatientTime.ToDate(now, patient.TimeZone));
        var period = ReportPeriod.Of(draft.From, draft.To, patient.TimeZone);
        var data = await ReportData.LoadAsync(database, patient, userId, period, now, cancellationToken);
        var book = new SourceBook(data);
        var blocks = await ReportBuilder.BuildAsync(draft.Type, data, book, cancellationToken);
        var incomplete = CheckRecords(data, book, draft.AllowIncomplete);
        var report = new Report
        {
            Id = draft.Id ?? Guid.CreateVersion7(),
            PatientId = patient.Id,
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
        return (report, data.Roles);
    }

    public static async Task SaveAsync(
        ZelarDbContext database, Report report, CancellationToken cancellationToken)
    {
        database.Add(report);
        // O texto do agente e o final ficam no relatório; a auditoria, que dura mais, só aponta para ele.
        database.AddAudit(
            report.PatientId, report.CreatedByUserId, "create", nameof(Report), report.Id, report.CreatedAt,
            after: new { report.Type, report.From, report.To, report.WithoutAi });
        await database.SaveNewAsync("PK_Reports", cancellationToken);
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
