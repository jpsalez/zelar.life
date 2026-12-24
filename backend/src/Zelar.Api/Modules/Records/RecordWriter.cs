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
            return (await RecordQueries.ResponseAsync(database, userId, existing, cancellationToken), false);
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
        var dose = await DoseOfAsync(database, patient, draft.TaskId, entry, cancellationToken);
        // A fila nunca descarta um registro (contrato 10.4).
        var others = await OtherRecordsAsync(
            database, userId, patient.Id, dose, draft.ConfirmDuplicate || origin.FromOutbox, cancellationToken);
        var record = await NewRecordAsync(
            database, userId, patient.Id, draft, entry, dose, roles, origin.Via, now, cancellationToken);
        await RecordMarks.MarkAsync(database, record, dose, others, draft.OverLimitReason, origin, cancellationToken);
        database.Add(record);
        if (dose is { Time: not null })
        {
            await Notifier.DoseRecordedAsync(database, record, patient.TimeZone, now, cancellationToken);
        }

        await NotifyAsync(database, record, NoticesOf(record), userId, now, cancellationToken);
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
        ApplyChange(database, record, userId, roles, change, at, createdAt, now);
        if (record.At != previousAt)
        {
            record.OffShift = !await ShiftRules.IsOnShiftAsync(
                database, record.AuthorUserId, patientId, record.At, cancellationToken);
        }

        await NotifyCorrectionAsync(
            database, record, previousStatus, previousAt, userId, now, cancellationToken);
        await CareSignalRules.ReviewAsync(database, record, now, cancellationToken);
        await database.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return (await RecordQueries.ResponseAsync(database, userId, record, cancellationToken), true);
    }

    private static async Task NotifyCorrectionAsync(
        ZelarDbContext database, CareRecord record, RecordStatus previousStatus, DateTimeOffset previousAt,
        Guid actorId, DateTimeOffset now, CancellationToken cancellationToken)
    {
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
            await PromoteAsync(database, record, itemId, now, cancellationToken);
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

    /// <summary>O reenvio devolve o que já foi gravado, mesmo que o corpo tenha mudado.</summary>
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

    private static async Task<Dose?> DoseOfAsync(
        ZelarDbContext database, Patient patient, string? taskId, Entry entry, CancellationToken cancellationToken)
    {
        if (taskId is null)
        {
            return null;
        }

        var dose = await FindDoseAsync(database, patient, taskId, entry.At, cancellationToken);
        return entry.Type == DayTasks.RecordTypeOf(dose.Plan) ? dose : throw RecordRules.Invalid();
    }

    /// <summary>Os já ativos na mesma dose; sem permissão para duplicar, recusa mostrando o que existe.</summary>
    private static async Task<List<CareRecord>> OtherRecordsAsync(
        ZelarDbContext database, Guid userId, Guid patientId, Dose? dose, bool mayDuplicate,
        CancellationToken cancellationToken)
    {
        if (dose is not { Time: not null })
        {
            return [];
        }

        var others = await ActiveDoseAsync(
            database, patientId, dose.Item.Id, dose.Date, dose.Time, cancellationToken);
        return others.Count == 0 || mayDuplicate
            ? others
            : throw new ApiError(
                409, "dose_already_recorded", "Esta dose já foi registrada.",
                await RecordQueries.ResponseAsync(database, userId, others[0], cancellationToken));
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
            // O registro avulso não tem item de onde copiar o título.
            Title = dose is null ? "" : PlanText.Title(dose.Plan),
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
            ByFamily = roles is [Role.Family],
        };

    private static async Task<Dose> FindDoseAsync(
        ZelarDbContext database, Patient patient, string taskId, DateTimeOffset at,
        CancellationToken cancellationToken)
    {
        var (itemId, date, time) = RecordRules.ParseTaskId(taskId);
        var item = await PlanQueries.ItemAsync(database, patient.Id, itemId, cancellationToken);
        // A folga de um dia é da dose da meia-noite dada pouco antes. Sem hora, só "se necessário": do contrário a
        // dose escaparia do índice que a torna única.
        if (date > PatientTime.ToDate(at, patient.TimeZone).AddDays(1) || !DayTasks.HasDose(item, date, time))
        {
            throw RecordRules.Invalid();
        }

        var instant = time is null ? at : PatientTime.ToInstant(date, time.Value, patient.TimeZone);
        return new(item, date, time, PlanQueries.At(item, instant));
    }

    /// <summary>Os registros ativos da dose, o principal primeiro.</summary>
    private static Task<List<CareRecord>> ActiveDoseAsync(
        ZelarDbContext database, Guid patientId, Guid itemId, DateOnly date, TimeOnly? time,
        CancellationToken cancellationToken) =>
        database.CareRecords
            .Include(record => record.Edits)
            .Where(record => record.PatientId == patientId && record.PlanItemId == itemId
                && record.ScheduledDate == date && record.ScheduledTime == time && record.DeletedAt == null)
            .OrderBy(record => record.IsDuplicate).ThenBy(record => record.ReceivedAt)
            .ToListAsync(cancellationToken);

    private static async Task PromoteAsync(
        ZelarDbContext database, CareRecord deleted, Guid itemId, DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        var remaining = await ActiveDoseAsync(
            database, deleted.PatientId, itemId, deleted.ScheduledDate!.Value, deleted.ScheduledTime,
            cancellationToken);
        if (remaining.Count == 0)
        {
            await Notifier.DoseUnrecordedAsync(database, deleted, cancellationToken);
            await database.SaveChangesAsync(cancellationToken);
            return;
        }

        remaining[0].IsDuplicate = false;
        remaining[0].UpdatedAt = now;
        if (remaining.Count == 1)
        {
            remaining[0].Flags = [.. remaining[0].Flags.Except([RecordFlag.PossibleDoubleDose])];
            await Notifier.DoubleDoseUndoneAsync(database, remaining[0].Id, now, cancellationToken);
        }

        await database.SaveChangesAsync(cancellationToken);
    }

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

        if (record.Flags.Contains(RecordFlag.PossibleDoubleDose))
        {
            yield return CareNotice.PossibleDoubleDose;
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
