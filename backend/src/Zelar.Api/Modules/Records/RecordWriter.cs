using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using Zelar.Api.Common;
using Zelar.Api.Data;
using Zelar.Api.Modules.Inbox;
using Zelar.Api.Modules.Patients;
using Zelar.Api.Modules.Plan;
using Zelar.Api.Modules.Shifts;
using Zelar.Api.Modules.Team;

namespace Zelar.Api.Modules.Records;

/// <summary>
/// As escritas de registro. Todas travam o paciente, que assim serializa as disputas pela mesma dose e a contagem do
/// "se necessário".
/// </summary>
public static class RecordWriter
{
    /// <summary>O que o aparelho lançou, já conferido.</summary>
    private record Entry(RecordType Type, string Data, string? Reason, DateTimeOffset At, DateTimeOffset CreatedAt);

    public static async Task<(CareRecordResponse Record, bool Created)> CreateAsync(
        ZelarDbContext database, Guid userId, Guid patientId, RecordDraft draft, RecordOrigin origin,
        DateTimeOffset now, CancellationToken cancellationToken)
    {
        if (draft.Id == Guid.Empty)
        {
            throw RecordRules.Invalid();
        }

        await using var transaction = await database.Database.BeginTransactionAsync(cancellationToken);
        var (patient, roles, _) = await PatientAccess.LockToRecordAsync(
            database, userId, patientId, origin.FromOutbox ? draft.CreatedAt : null, cancellationToken);
        if (await ExistingAsync(database, userId, patientId, draft.Id, cancellationToken) is { } existing)
        {
            var saved = await RecordQueries.ResponseAsync(database, userId, existing, cancellationToken);
            return RecordResend.Matches(existing, draft, origin.FromOutbox)
                ? (saved, false)
                : throw new ApiError(
                    409, "conflict", "Este registro já foi salvo de outro jeito. Confira o que ficou gravado.", saved);
        }

        var record = await AddAsync(database, userId, patient, roles, draft, origin, now, cancellationToken);
        await database.SaveNewAsync("PK_CareRecords", cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return (await RecordQueries.ResponseAsync(database, userId, record, cancellationToken), true);
    }

    /// <summary>
    /// Confere, marca, avisa e acrescenta um registro novo. Chamado com o paciente travado; quem chama grava.
    /// </summary>
    public static async Task<CareRecord> AddAsync(
        ZelarDbContext database, Guid userId, Patient patient, Role[] roles, RecordDraft draft, RecordOrigin origin,
        DateTimeOffset now, CancellationToken cancellationToken)
    {
        await PatientAccess.RequireConsentAsync(database, patient.Id, cancellationToken);
        var entry = Read(draft);
        RecordRules.CheckRetroactive(entry.At, entry.CreatedAt, roles);
        var dose = await RecordDoses.DoseOfAsync(
            database, patient, draft.TaskId, entry.Type, entry.At, cancellationToken);
        if (dose is null && entry.Type == RecordType.Medication && !origin.FromOutbox)
        {
            var name = UnplannedMedication.NameIn(entry.Data);
            UnplannedMedication.CheckName(name);
            if (RecordMarks.IsTaken(draft.Status) && !draft.ConfirmMedication)
            {
                // Pelo assistente a alergia não impede o relato do que já foi dado: vai no cartão.
                await UnplannedMedication.RequireConfirmationAsync(
                    database, patient, name, entry.At, confirmAllergy: origin.Via != AuditVia.Assistant,
                    cancellationToken);
            }
        }

        // A fila nunca descarta um registro (contrato 10.4).
        var others = await RecordDoses.OtherRecordsAsync(
            database, userId, patient.Id, dose, draft.ConfirmDuplicate || origin.FromOutbox, cancellationToken);
        // Pelo assistente não impede o relato: vai no cartão, como a alergia.
        if (dose?.Plan is MedicationData planned && RecordMarks.IsTaken(draft.Status) && !draft.ConfirmMedication
            && !origin.FromOutbox && origin.Via != AuditVia.Assistant)
        {
            await UnplannedMedication.RequireConfirmationAsync(
                database, patient, draft.Id, planned, entry.At, cancellationToken);
        }

        var record = await NewRecordAsync(
            database, userId, patient.Id, draft, entry, dose, roles, origin.Via, now, cancellationToken);
        await RecordMarks.MarkAsync(database, record, dose, others, draft.OverLimitReason, origin, cancellationToken);
        database.Add(record);
        if (dose is { Time: not null })
        {
            await Notifier.DoseRecordedAsync(database, record, patient.TimeZone, now, cancellationToken);
        }

        await NotifyAsync(database, record, NoticesOf(record), userId, now, cancellationToken);
        if (UnplannedMedication.IsGiven(record))
        {
            await NotifyUnplannedAsync(database, record, patient, userId, now, cancellationToken);
        }

        await RecordDoses.ReviewConflictAsync(database, record, [.. others, record], now, cancellationToken);
        await CareSignalRules.ReviewAsync(database, record, now, cancellationToken);
        return record;
    }

    /// <returns><c>Applied</c> é falso no reenvio, pela fila, de uma correção já feita.</returns>
    public static async Task<(CareRecordResponse Record, bool Applied)> CorrectAsync(
        ZelarDbContext database, Guid userId, Guid patientId, Guid recordId, RecordChange change, bool fromOutbox,
        DateTimeOffset now, CancellationToken cancellationToken)
    {
        await using var transaction = await database.Database.BeginTransactionAsync(cancellationToken);
        var roles = await LockForChangeAsync(
            database, userId, patientId, fromOutbox ? change.CreatedAt : null, cancellationToken);
        var record = await RecordQueries.FindAsync(database, patientId, recordId, cancellationToken);
        var (at, createdAt) = (change.At.ToUniversalTime(), change.CreatedAt.ToUniversalTime());
        if (fromOutbox && record.Edits.Any(edit => edit.UserId == userId && edit.At == createdAt))
        {
            return (await RecordQueries.ResponseAsync(database, userId, record, cancellationToken), false);
        }

        await PatientAccess.RequireConsentAsync(database, patientId, cancellationToken);
        if (record.DeletedAt is not null)
        {
            throw ApiError.NotFound();
        }

        RecordRules.CheckAuthorWindow(record, userId, roles, createdAt, "correction_window_closed");
        if (record.Version != change.Version)
        {
            throw new ApiError(
                409, "conflict", "Alguém alterou este registro antes de você. Confira e tente de novo.",
                await RecordQueries.ResponseAsync(database, userId, record, cancellationToken));
        }

        var (previousStatus, previousAt) = (record.Status, record.At);
        var previouslyGiven = UnplannedMedication.IsGiven(record) ? record.Title : null;
        ApplyChange(database, record, userId, roles, change, at, createdAt, now);
        if (record.At != previousAt)
        {
            record.OffShift = !await ShiftRules.IsOnShiftAsync(
                database, record.AuthorUserId, patientId, record.At, cancellationToken);
        }

        await NotifyCorrectionAsync(
            database, record, previousStatus, previousAt, userId, now, cancellationToken);
        if ((UnplannedMedication.IsGiven(record) ? record.Title : null) != previouslyGiven)
        {
            await NotifyUnplannedCorrectionAsync(database, record, userId, now, cancellationToken);
        }

        await RecordDoses.ReviewConflictAsync(database, record, now, cancellationToken);
        await CareSignalRules.ReviewAsync(database, record, now, cancellationToken);
        await database.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return (await RecordQueries.ResponseAsync(database, userId, record, cancellationToken), true);
    }

    private static async Task NotifyCorrectionAsync(
        ZelarDbContext database, CareRecord record, RecordStatus previousStatus, DateTimeOffset previousAt,
        Guid actorId, DateTimeOffset now, CancellationToken cancellationToken)
    {
        // Corrigido, o que havia para conferir nele está visto; o que continuar é apontado de novo.
        await Notifier.RecordCheckedAsync(database, record.Id, now, cancellationToken);
        if (previousStatus == RecordStatus.NotDone && record.Status != RecordStatus.NotDone)
        {
            await Notifier.RetractAsync(
                database, SubjectTypes.Record, record.Id.ToString(), InboxKind.MedicationMissed, cancellationToken);
        }

        if (RecordMarks.IsTaken(previousStatus) && !RecordMarks.IsTaken(record.Status)
            && record.ScheduledTime is not null)
        {
            await Notifier.DoseNotTakenAsync(database, record, cancellationToken);
        }

        if (previousStatus != RecordStatus.NotDone
            && record is { Type: RecordType.Medication, Status: RecordStatus.NotDone })
        {
            await NotifyAsync(
                database, record, [CareNotice.MedicationNotDone], actorId, now, cancellationToken);
        }

        if ((record.At != previousAt || !RecordMarks.IsTaken(previousStatus))
            && await RecordMarks.FlagOverLimitAsync(database, record, cancellationToken))
        {
            await NotifyAsync(database, record, [CareNotice.OverLimit], actorId, now, cancellationToken);
        }
    }

    /// <summary>Outro remédio, ou um que afinal foi ou não foi dado: o aviso anterior não vale mais.</summary>
    private static async Task NotifyUnplannedCorrectionAsync(
        ZelarDbContext database, CareRecord record, Guid actorId, DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        await Notifier.RetractUnplannedAsync(database, record.Id, cancellationToken);
        if (UnplannedMedication.IsGiven(record))
        {
            var patient = (await database.Patients.FindAsync([record.PatientId], cancellationToken))!;
            await NotifyUnplannedAsync(database, record, patient, actorId, now, cancellationToken);
        }
    }

    private static async Task NotifyUnplannedAsync(
        ZelarDbContext database, CareRecord record, Patient patient, Guid actorId, DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        var notice = await UnplannedMedication.NoticeAsync(database, record, patient, cancellationToken);
        await NotifyAsync(database, record, [notice], actorId, now, cancellationToken);
    }

    /// <summary>Confere a correção e a aplica, guardando o que o registro dizia antes.</summary>
    private static void ApplyChange(
        ZelarDbContext database, CareRecord record, Guid userId, Role[] roles, RecordChange change,
        DateTimeOffset at, DateTimeOffset createdAt, DateTimeOffset now)
    {
        if (string.IsNullOrWhiteSpace(change.CorrectionReason))
        {
            throw new ApiError(409, "reason_required", "Informe o motivo da correção.");
        }

        RecordRules.CheckLength(change.CorrectionReason);
        var (type, data) = RecordData.Read(change.Data);
        if (type != record.Type)
        {
            throw RecordRules.Invalid();
        }

        var reason = RecordRules.ReasonFor(change.Status, change.Reason);
        RecordRules.Check(change.Note, at, createdAt, data);
        if (at != record.At)
        {
            RecordRules.CheckRetroactive(at, createdAt, roles);
        }

        if (record is { Type: RecordType.Medication, PlanItemId: null })
        {
            var name = UnplannedMedication.NameIn(data);
            // O lançado antes de haver nome pode continuar sem ele.
            if (record.Title.Length > 0 || name.Length > 0)
            {
                UnplannedMedication.CheckName(name);
            }

            record.Title = name;
        }

        var before = Snapshot(record);
        record.Status = change.Status;
        record.Reason = reason;
        record.Note = change.Note;
        record.Data = data;
        record.At = at;
        record.UpdatedAt = now;
        database.Add(new RecordEdit
        {
            RecordId = record.Id,
            UserId = userId,
            At = createdAt,
            ReceivedAt = now,
            Reason = change.CorrectionReason.Trim(),
            Before = before.ToJsonString(),
        });
        database.AddAudit(
            record.PatientId, userId, "update", nameof(CareRecord), record.Id, now, before, Snapshot(record));
    }

    /// <summary>Exclusão lógica; repetir não muda nada.</summary>
    /// <returns>Falso se já estava desfeito.</returns>
    public static async Task<bool> UndoAsync(
        ZelarDbContext database, Guid userId, Guid patientId, Guid recordId, DateTimeOffset createdAt,
        bool fromOutbox, DateTimeOffset now, CancellationToken cancellationToken)
    {
        await using var transaction = await database.Database.BeginTransactionAsync(cancellationToken);
        var roles = await LockForChangeAsync(
            database, userId, patientId, fromOutbox ? createdAt : null, cancellationToken);
        var record = await RecordQueries.FindAsync(database, patientId, recordId, cancellationToken);
        RecordRules.CheckAuthorWindow(record, userId, roles, createdAt, "undo_expired");
        if (record.DeletedAt is not null)
        {
            return false;
        }

        await PatientAccess.RequireConsentAsync(database, patientId, cancellationToken);
        await RemoveAsync(database, record, userId, AuditVia.Form, now, cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return true;
    }

    /// <summary>A exclusão lógica em si, já conferida. Grava, dentro da transação de quem chama.</summary>
    public static async Task RemoveAsync(
        ZelarDbContext database, CareRecord record, Guid userId, AuditVia via, DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        record.DeletedAt = now;
        record.UpdatedAt = now;
        record.DeletedByUserId = userId;
        database.AddAudit(
            record.PatientId, userId, "delete", nameof(CareRecord), record.Id, now, Snapshot(record), via: via);
        await Notifier.ResolveAsync(
            database, SubjectTypes.Record, [record.Id.ToString()], now, cancellationToken);
        await CareSignalRules.ReviewAsync(database, record, now, cancellationToken);
        // Gravado antes de promover: os dois não podem ocupar o índice da dose ao mesmo tempo.
        await database.SaveChangesAsync(cancellationToken);
        if (record is { ScheduledTime: not null, PlanItemId: { } itemId })
        {
            await RecordDoses.PromoteAsync(database, record, itemId, now, cancellationToken);
        }
    }

    private static async Task<Role[]> LockForChangeAsync(
        ZelarDbContext database, Guid userId, Guid patientId, DateTimeOffset? queuedAt,
        CancellationToken cancellationToken)
    {
        var (_, roles, removedAt) = await PatientAccess.LockToRecordAsync(
            database, userId, patientId, queuedAt, cancellationToken);
        // Quem foi removido só mexe no que é dele: a hora do lançamento vem do aparelho e pode ser recuada.
        return removedAt is not null ? [.. roles.Where(role => role != Role.Responsible)] : roles;
    }

    private static async Task<CareRecord?> ExistingAsync(
        ZelarDbContext database, Guid userId, Guid patientId, Guid recordId, CancellationToken cancellationToken)
    {
        var existing = await database.CareRecords
            .Include(record => record.Edits)
            .SingleOrDefaultAsync(record => record.Id == recordId, cancellationToken);
        return existing is null || (existing.PatientId == patientId && existing.AuthorUserId == userId)
            ? existing
            : throw ClientIds.InUse();
    }

    private static Entry Read(RecordDraft draft)
    {
        var (type, data) = RecordData.Read(draft.Data);
        // O banco só aceita instantes em UTC.
        var (at, createdAt) = (draft.At.ToUniversalTime(), draft.CreatedAt.ToUniversalTime());
        var reason = RecordRules.ReasonFor(draft.Status, draft.Reason);
        RecordRules.Check(draft.Note, at, createdAt, data);
        RecordRules.CheckLength(draft.OverLimitReason);
        return new(type, data, reason, at, createdAt);
    }

    private static async Task<CareRecord> NewRecordAsync(
        ZelarDbContext database, Guid userId, Guid patientId, RecordDraft draft, Entry entry, Dose? dose,
        Role[] roles, AuditVia via, DateTimeOffset now, CancellationToken cancellationToken) => new()
        {
            Id = draft.Id,
            PatientId = patientId,
            AuthorUserId = userId,
            PlanItemId = dose?.Item.Id,
            ScheduledDate = dose?.Date,
            ScheduledTime = dose?.Time,
            Type = entry.Type,
            // O avulso não tem item de onde copiar o título; só o remédio diz o nome.
            Title = dose is null ? UnplannedMedication.NameIn(entry.Data) : PlanText.Title(dose.Plan),
            Status = draft.Status,
            Reason = entry.Reason,
            Note = draft.Note,
            Data = entry.Data,
            At = entry.At,
            CreatedAt = entry.CreatedAt,
            ReceivedAt = now,
            UpdatedAt = now,
            PlanVersion = draft.PlanVersion,
            Via = via,
            OffShift = !await ShiftRules.IsOnShiftAsync(database, userId, patientId, entry.At, cancellationToken),
            ByFamily = roles.Contains(Role.Family) && !roles.Contains(Role.Responsible),
        };

    private static IEnumerable<CareNotice> NoticesOf(CareRecord record)
    {
        if (record is { Type: RecordType.Medication, Status: RecordStatus.NotDone })
        {
            yield return CareNotice.MedicationNotDone;
        }

        if (record.Type == RecordType.Incident)
        {
            yield return CareNotice.Incident;
        }

        if (record.Flags.Contains(RecordFlag.OverLimit))
        {
            yield return CareNotice.OverLimit;
        }

        if (record.Flags.Contains(RecordFlag.PlanChanged))
        {
            yield return CareNotice.PlanChanged;
        }
    }

    private static async Task NotifyAsync(
        ZelarDbContext database, CareRecord record, IEnumerable<CareNotice> notices, Guid actorId,
        DateTimeOffset now, CancellationToken cancellationToken)
    {
        foreach (var notice in notices)
        {
            await Notifier.CareRecordedAsync(database, notice, record, actorId, now, cancellationToken);
        }
    }

    /// <summary>O que uma correção pode mudar, como fica na auditoria e no "antes".</summary>
    public static JsonObject Snapshot(CareRecord record) => new()
    {
        ["status"] = JsonSerializer.SerializeToNode(record.Status, ApiJson.Options),
        ["reason"] = record.Reason,
        ["note"] = record.Note,
        ["data"] = JsonNode.Parse(record.Data),
        ["at"] = record.At,
    };
}
