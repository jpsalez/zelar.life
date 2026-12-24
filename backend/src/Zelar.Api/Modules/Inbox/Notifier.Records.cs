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
            CareNotice.OverLimit => (InboxKind.RecordToCheck, "", "Limite de doses passado"),
            CareNotice.PlanChanged => (InboxKind.RecordToCheck, "", "Registro com plano antigo"),
            _ => throw new ArgumentOutOfRangeException(nameof(notice)),
        };
        var dedupKey = kind == InboxKind.RecordToCheck ? CheckKey(record.Id, notice) : $"{key}:{record.Id}";
        // O avulso não tem título, e o texto da ocorrência não entra no aviso.
        var detail = record.Title is ""
            ? $"Registrada por {await NameAsync(database, record.AuthorUserId, cancellationToken)}"
            : record.Title;
        Role[] roles = kind == InboxKind.Incident ? [Role.Responsible, Role.Family] : [Role.Responsible];
        // Conferir o registro cabe ao responsável, mesmo quando foi ele quem registrou.
        var excluded = kind == InboxKind.RecordToCheck ? Guid.Empty : actorId;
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

    /// <summary>Sobrou um registro só: a dose dupla se desfez, ainda que haja outro motivo para conferi-lo.</summary>
    public static async Task DoubleDoseUndoneAsync(
        ZelarDbContext database, Guid recordId, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var dedupKey = CheckKey(recordId, CareNotice.PossibleDoubleDose);
        var items = await database.InboxItems
            .Where(item => item.DedupKey == dedupKey && item.ResolvedAt == null)
            .ToListAsync(cancellationToken);
        await CloseAsync(database, items, now, cancellationToken);
    }

    private static string CheckKey(Guid recordId, CareNotice notice) => $"record_to_check:{recordId}:{notice}";
}
