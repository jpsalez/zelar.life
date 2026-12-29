using Microsoft.EntityFrameworkCore;
using Zelar.Api.Data;
using Zelar.Api.Modules.Records;
using Zelar.Api.Modules.Team;

namespace Zelar.Api.Modules.Inbox;

public enum CareNotice
{
    MedicationNotDone,
    Incident,
    PossibleDoubleDose,
    OverLimit,
    PlanChanged,
    DifferentDoseRecords,
    UnplannedMedication,
    AllergyMedication,
    SimilarToPlan,
}

public static partial class Notifier
{
    public static async Task CareRecordedAsync(
        ZelarDbContext database, CareNotice notice, CareRecord record, Guid actorId, DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        var (kind, key, title) = notice switch
        {
            CareNotice.MedicationNotDone => (InboxKind.MedicationMissed, "medication_missed", "Medicação não dada"),
            CareNotice.Incident => (InboxKind.Incident, "incident", "Ocorrência"),
            CareNotice.PossibleDoubleDose => (InboxKind.RecordToCheck, "", "Possível dose dupla"),
            CareNotice.DifferentDoseRecords =>
                (InboxKind.RecordToCheck, "", "Registros diferentes da mesma dose: confira"),
            CareNotice.OverLimit => (InboxKind.RecordToCheck, "", "Limite de doses passado"),
            CareNotice.PlanChanged => (InboxKind.RecordToCheck, "", "Registro com plano antigo"),
            CareNotice.UnplannedMedication => (InboxKind.RecordToCheck, "", "Remédio fora do plano"),
            CareNotice.AllergyMedication => (InboxKind.RecordToCheck, "", "Dado um remédio das alergias"),
            CareNotice.SimilarToPlan =>
                (InboxKind.RecordToCheck, "", "Remédio parecido com um do plano, registrado por fora"),
            _ => throw new ArgumentOutOfRangeException(nameof(notice)),
        };
        var dedupKey = kind == InboxKind.RecordToCheck ? CheckKey(record.Id, notice) : $"{key}:{record.Id}";
        // O avulso não tem título, e o texto da ocorrência não entra no aviso.
        var detail = record.Title is ""
            ? $"Registrada por {await NameAsync(database, record.AuthorUserId, cancellationToken)}"
            : record.Title;
        Role[] roles = kind == InboxKind.Incident ? [Role.Responsible, Role.Family] : [Role.Responsible];
        // Conferir o registro cabe ao responsável, mesmo quando foi ele quem registrou.
        // O fora do plano é só notícia: quem deu já sabe.
        var excluded = kind == InboxKind.RecordToCheck && notice != CareNotice.UnplannedMedication
            ? Guid.Empty
            : actorId;
        await NotifyAsync(
            database,
            new(record.PatientId, kind, SubjectTypes.Record, record.Id.ToString(), dedupKey, title, detail, record.At),
            await MembersAsync(database, record.PatientId, excluded, cancellationToken, roles), now,
            cancellationToken);
    }

    /// <summary>Avisa todos os responsáveis, inclusive quem registrou: a decisão sobre o sinal é deles.</summary>
    public static async Task CareSignalAsync(
        ZelarDbContext database, CareSignal signal, string subject, int times, DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        var (title, missed) = signal.Kind == CareSignalKind.MealMissed
            ? ("Refeição não feita várias vezes", "não feita")
            : ("Medicação não dada várias vezes", "não dada");
        await NotifyAsync(
            database,
            new(signal.PatientId, InboxKind.CareSignal, SubjectTypes.CareSignal, signal.Id.ToString(),
                $"care_signal:{signal.Id}", title, $"{subject}: {missed} {times} vezes em 7 dias", now),
            await MembersAsync(database, signal.PatientId, Guid.Empty, cancellationToken, Role.Responsible), now,
            cancellationToken);
    }

    /// <summary>
    /// Deixa em aberto só o aviso da contradição que a dose tem agora, um para os registros dela.
    /// </summary>
    public static async Task DoseConflictAsync(
        ZelarDbContext database, CareNotice? conflict, CareRecord changed, IReadOnlyCollection<CareRecord> active,
        DateTimeOffset now, CancellationToken cancellationToken)
    {
        CareNotice[] conflicts = [CareNotice.PossibleDoubleDose, CareNotice.DifferentDoseRecords];
        var keys = active.SelectMany(record => conflicts.Select(notice => CheckKey(record.Id, notice))).ToList();
        var items = await database.InboxItems.Where(item => keys.Contains(item.DedupKey))
            .ToListAsync(cancellationToken);
        var open = items.Where(item => item.ResolvedAt is null).ToList();
        var standing = open
            .Where(item => active.Any(
                record => conflict is { } current && item.DedupKey == CheckKey(record.Id, current)))
            .ToList();
        await CloseAsync(database, [.. open.Except(standing)], now, cancellationToken);
        if (conflict is not { } raised || standing.Count > 0)
        {
            return;
        }

        // Uma contradição que voltou precisa de um aviso novo: o antigo sai antes, pela chave única.
        var previous = items.Where(item => item.DedupKey == CheckKey(changed.Id, raised)).ToList();
        if (previous.Count > 0)
        {
            database.RemoveRange(previous);
            await database.SaveChangesAsync(cancellationToken);
        }

        await CareRecordedAsync(database, raised, changed, Guid.Empty, now, cancellationToken);
    }

    /// <summary>Limite passado e plano antigo do registro, que a correção encerra.</summary>
    public static Task RecordCheckedAsync(
        ZelarDbContext database, Guid recordId, DateTimeOffset now, CancellationToken cancellationToken) =>
        CheckedAsync(
            database, [CheckKey(recordId, CareNotice.OverLimit), CheckKey(recordId, CareNotice.PlanChanged)], now,
            cancellationToken);

    /// <summary>Tira os avisos do remédio fora do plano, para que o corrigido possa avisar de novo.</summary>
    public static async Task RetractUnplannedAsync(
        ZelarDbContext database, Guid recordId, CancellationToken cancellationToken)
    {
        string[] keys =
        [
            CheckKey(recordId, CareNotice.UnplannedMedication), CheckKey(recordId, CareNotice.AllergyMedication),
            CheckKey(recordId, CareNotice.SimilarToPlan),
        ];
        database.RemoveRange(
            await database.InboxItems.Where(item => keys.Contains(item.DedupKey)).ToListAsync(cancellationToken));
        await database.SaveChangesAsync(cancellationToken);
    }

    /// <summary>Fecha, em todas as caixas, os avisos de registro para conferir.</summary>
    public static async Task CheckedAsync(
        ZelarDbContext database, string[] keys, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var items = await database.InboxItems
            .Where(item => keys.Contains(item.DedupKey) && item.ResolvedAt == null)
            .ToListAsync(cancellationToken);
        await CloseAsync(database, items, now, cancellationToken);
    }

    private static string CheckKey(Guid recordId, CareNotice notice) => $"record_to_check:{recordId}:{notice}";
}
