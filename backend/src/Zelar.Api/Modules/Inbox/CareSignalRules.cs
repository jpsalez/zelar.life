using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Zelar.Api.Common;
using Zelar.Api.Data;
using Zelar.Api.Modules.Records;

namespace Zelar.Api.Modules.Inbox;

public static class CareSignalRules
{
    private const int WindowDays = 7;
    private const int Misses = 3;

    private record MissedDose(DateOnly Date, Guid[] RecordIds);

    /// <summary>
    /// A mesma medicação ou refeição "não feito" 3 vezes em 7 dias (contrato 8, sinais). Chamado a cada registro
    /// criado, corrigido ou desfeito, com o paciente travado; quem chama grava.
    /// </summary>
    public static async Task ReviewAsync(
        ZelarDbContext database, CareRecord record, DateTimeOffset now, CancellationToken cancellationToken)
    {
        // Avulso não diz de qual remédio ou refeição é.
        if (record is not { PlanItemId: { } itemId, ScheduledDate: { } date }
            || record.Type is not (RecordType.Medication or RecordType.Meal))
        {
            return;
        }

        var isMeal = record.Type == RecordType.Meal;
        var kind = isMeal ? CareSignalKind.MealMissed : CareSignalKind.MedicationMissed;
        // Os horários de um remédio somam; almoço e jantar são refeições diferentes.
        var key = isMeal ? string.Create(CultureInfo.InvariantCulture, $"{itemId}@{record.ScheduledTime:HH:mm}")
            : itemId.ToString();
        var missed = await MissedDosesAsync(database, record, date, cancellationToken);
        var signals = await SignalsAsync(database, record.PatientId, kind, key, cancellationToken);
        foreach (var signal in signals.Where(signal => signal.Decision is null && Covers(signal.WindowEnd, date)))
        {
            await RecheckAsync(database, signal, missed, cancellationToken);
        }

        await RaiseAsync(database, record, kind, key, missed, signals, now, cancellationToken);
    }

    /// <summary>Um aviso por janela: a que se sobrepõe a outra já sinalizada não avisa de novo.</summary>
    private static async Task RaiseAsync(
        ZelarDbContext database, CareRecord record, CareSignalKind kind, string key, MissedDose[] missed,
        CareSignal[] signals, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var date = record.ScheduledDate!.Value;
        DateOnly? end = missed.Select(dose => dose.Date)
            .Where(day => day >= date && InWindow(missed, day).Length >= Misses && !IsSignaled(day))
            .Order()
            .Cast<DateOnly?>()
            .FirstOrDefault();
        if (end is not { } windowEnd)
        {
            return;
        }

        var doses = InWindow(missed, windowEnd);
        var added = new CareSignal
        {
            PatientId = record.PatientId,
            Kind = kind,
            SubjectKey = key,
            WindowEnd = windowEnd,
            Evidence = EvidenceOf(doses),
        };
        database.Add(added);
        await Notifier.CareSignalAsync(database, added, record.Title, doses.Length, now, cancellationToken);

        bool IsSignaled(DateOnly day) => signals.Any(signal =>
            Math.Abs(signal.WindowEnd.DayNumber - day.DayNumber) < WindowDays
            && database.Entry(signal).State != EntityState.Deleted);
    }

    private static bool Covers(DateOnly windowEnd, DateOnly date) =>
        date <= windowEnd && date > windowEnd.AddDays(-WindowDays);

    private static MissedDose[] InWindow(MissedDose[] missed, DateOnly windowEnd) =>
        [.. missed.Where(dose => Covers(windowEnd, dose.Date))];

    private static Guid[] EvidenceOf(MissedDose[] doses) => [.. doses.SelectMany(dose => dose.RecordIds).Order()];

    /// <summary>O sinal que perdeu a base some, com o aviso; o que foi decidido fica.</summary>
    private static async Task RecheckAsync(
        ZelarDbContext database, CareSignal signal, MissedDose[] missed, CancellationToken cancellationToken)
    {
        var doses = InWindow(missed, signal.WindowEnd);
        if (doses.Length >= Misses)
        {
            signal.Evidence = EvidenceOf(doses);
            return;
        }

        await Notifier.RetractAsync(
            database, SubjectTypes.CareSignal, signal.Id.ToString(), InboxKind.CareSignal, cancellationToken);
        database.Remove(signal);
    }

    /// <summary>
    /// As doses do mesmo assunto não feitas em volta do dia. Dose com outro registro "feito" ou "parcial" não conta,
    /// e a registrada duas vezes conta uma.
    /// </summary>
    private static async Task<MissedDose[]> MissedDosesAsync(
        ZelarDbContext database, CareRecord record, DateOnly date, CancellationToken cancellationToken)
    {
        var (from, to) = (date.AddDays(1 - WindowDays), date.AddDays(WindowDays - 1));
        await database.CareRecords
            .Where(other => other.PatientId == record.PatientId && other.PlanItemId == record.PlanItemId
                && other.ScheduledDate >= from && other.ScheduledDate <= to)
            .LoadAsync(cancellationToken);
        // O que está em memória inclui o que a transação ainda não gravou.
        var active = database.CareRecords.Local.Where(other =>
            other.PatientId == record.PatientId && other.PlanItemId == record.PlanItemId && other.Type == record.Type
            && other.ScheduledDate >= from && other.ScheduledDate <= to && other.DeletedAt == null
            && (record.Type != RecordType.Meal || other.ScheduledTime == record.ScheduledTime));
        return
        [
            .. active
                // Sem hora, o "se necessário": cada registro é uma dose.
                .GroupBy(other => (Date: other.ScheduledDate!.Value, other.ScheduledTime,
                    Own: other.ScheduledTime is null ? other.Id : Guid.Empty))
                .Where(dose => !dose.Any(other => RecordMarks.IsTaken(other.Status))
                    && dose.Any(other => other.Status == RecordStatus.NotDone))
                .Select(dose => new MissedDose(dose.Key.Date,
                    [.. dose.Where(other => other.Status == RecordStatus.NotDone).Select(other => other.Id)])),
        ];
    }

    private static async Task<CareSignal[]> SignalsAsync(
        ZelarDbContext database, Guid patientId, CareSignalKind kind, string key,
        CancellationToken cancellationToken)
    {
        await database.CareSignals
            .Where(signal => signal.PatientId == patientId && signal.Kind == kind && signal.SubjectKey == key)
            .LoadAsync(cancellationToken);
        return
        [
            .. database.CareSignals.Local.Where(
                signal => signal.PatientId == patientId && signal.Kind == kind && signal.SubjectKey == key),
        ];
    }

    /// <summary>"É importante" ou "Dispensar": vale a primeira decisão.</summary>
    public static async Task DecideAsync(
        ZelarDbContext database, Guid userId, Guid patientId, Guid signalId, CareSignalDecision decision,
        DateTimeOffset now, CancellationToken cancellationToken)
    {
        await using var transaction = await database.Database.BeginTransactionAsync(cancellationToken);
        await PatientAccess.LockAsync(database, userId, patientId, Permission.Edit, cancellationToken);
        var signal = await database.CareSignals.SingleOrDefaultAsync(
            entity => entity.Id == signalId && entity.PatientId == patientId, cancellationToken)
            ?? throw ApiError.NotFound();
        if (signal.Decision is not null)
        {
            return;
        }

        signal.Decision = decision;
        signal.DecidedByUserId = userId;
        signal.DecidedAt = now;
        database.AddAudit(patientId, userId, "decide", nameof(CareSignal), signal.Id, now, after: new { decision });
        await Notifier.ResolveAsync(
            database, SubjectTypes.CareSignal, [signal.Id.ToString()], now, cancellationToken);
        await database.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
    }
}
