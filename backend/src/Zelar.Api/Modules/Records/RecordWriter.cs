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
    /// <summary>A dose ou ocorrência que o registro atende, pela versão do plano que valia nela.</summary>
    private record Dose(Guid ItemId, DateOnly Date, TimeOnly? Time, PlanData Plan);

    /// <summary>O que o aparelho lançou, já conferido.</summary>
    private record Entry(RecordType Type, string Data, string? Reason, DateTimeOffset At, DateTimeOffset CreatedAt);

    public static async Task<(CareRecordResponse Record, bool Created)> CreateAsync(
        ZelarDbContext database, Guid userId, Guid patientId, RecordDraft draft, DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        if (draft.Id == Guid.Empty)
        {
            throw RecordRules.Invalid();
        }

        await using var transaction = await database.Database.BeginTransactionAsync(cancellationToken);
        var patient = await PatientAccess.LockAsync(
            database, userId, patientId, Permission.RecordCare, cancellationToken);
        if (await ExistingAsync(database, userId, patientId, draft.Id, cancellationToken) is { } existing)
        {
            return (await RecordQueries.ResponseAsync(database, existing, cancellationToken), false);
        }

        await PatientAccess.RequireConsentAsync(database, patientId, cancellationToken);
        var entry = Read(draft);
        var roles = await PatientAccess.RolesAsync(database, userId, patientId, cancellationToken);
        RecordRules.CheckRetroactive(entry.At, entry.CreatedAt, roles);
        var dose = draft.TaskId is null
            ? null
            : await FindDoseAsync(database, patient, draft.TaskId, entry.At, cancellationToken);
        if (dose is not null && entry.Type != DayTasks.RecordTypeOf(dose.Plan))
        {
            throw RecordRules.Invalid();
        }

        var others = dose is { Time: not null }
            ? await ActiveDoseAsync(database, patientId, dose.ItemId, dose.Date, dose.Time, cancellationToken)
            : [];
        if (others.Count > 0 && !draft.ConfirmDuplicate)
        {
            throw new ApiError(
                409, "dose_already_recorded", "Esta dose já foi registrada.",
                await RecordQueries.ResponseAsync(database, others[0], cancellationToken));
        }

        var record = await NewRecordAsync(
            database, userId, patientId, draft, entry, dose, roles, now, cancellationToken);
        await MarkAsync(database, record, dose, others, draft.OverLimitReason, cancellationToken);
        database.Add(record);
        await NotifyAsync(database, record, NoticesOf(record), cancellationToken);
        await database.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return (await RecordQueries.ResponseAsync(database, record, cancellationToken), true);
    }

    public static async Task<CareRecordResponse> CorrectAsync(
        ZelarDbContext database, Guid userId, Guid patientId, Guid recordId, RecordChange change, DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        await using var transaction = await database.Database.BeginTransactionAsync(cancellationToken);
        var roles = await LockForChangeAsync(database, userId, patientId, cancellationToken);
        var record = await RecordQueries.FindAsync(database, patientId, recordId, cancellationToken);
        if (record.DeletedAt is not null)
        {
            throw ApiError.NotFound();
        }

        var (at, createdAt) = (change.At.ToUniversalTime(), change.CreatedAt.ToUniversalTime());
        RecordRules.CheckAuthorWindow(record, userId, roles, createdAt, "correction_window_closed");
        if (record.Version != change.Version)
        {
            throw new ApiError(
                409, "conflict", "Alguém alterou este registro antes de você. Confira e tente de novo.",
                await RecordQueries.ResponseAsync(database, record, cancellationToken));
        }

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
        var movedInTime = at != record.At;
        if (movedInTime)
        {
            RecordRules.CheckRetroactive(at, createdAt, roles);
        }

        var before = Snapshot(record);
        var wasNotDone = record.Status == RecordStatus.NotDone;
        var wasTaken = IsTaken(record.Status);
        record.Status = change.Status;
        record.Reason = reason;
        record.Note = change.Note;
        record.Data = data;
        record.At = at;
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
            patientId, userId, "update", nameof(CareRecord), record.Id, now, before, Snapshot(record));
        if (!wasNotDone && record is { Type: RecordType.Medication, Status: RecordStatus.NotDone })
        {
            await NotifyAsync(database, record, [CareNotice.MedicationNotDone], cancellationToken);
        }

        if ((movedInTime || !wasTaken) && await FlagOverLimitAsync(database, record, cancellationToken))
        {
            await NotifyAsync(database, record, [CareNotice.OverLimit], cancellationToken);
        }

        await database.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return await RecordQueries.ResponseAsync(database, record, cancellationToken);
    }

    /// <summary>Exclusão lógica; repetir não muda nada.</summary>
    public static async Task UndoAsync(
        ZelarDbContext database, Guid userId, Guid patientId, Guid recordId, DateTimeOffset createdAt,
        DateTimeOffset now, CancellationToken cancellationToken)
    {
        await using var transaction = await database.Database.BeginTransactionAsync(cancellationToken);
        var roles = await LockForChangeAsync(database, userId, patientId, cancellationToken);
        var record = await RecordQueries.FindAsync(database, patientId, recordId, cancellationToken);
        RecordRules.CheckAuthorWindow(record, userId, roles, createdAt, "undo_expired");
        if (record.DeletedAt is not null)
        {
            return;
        }

        record.DeletedAt = now;
        record.DeletedByUserId = userId;
        database.AddAudit(patientId, userId, "delete", nameof(CareRecord), record.Id, now, Snapshot(record));
        // Gravado antes de promover: os dois não podem ocupar o índice da dose ao mesmo tempo.
        await database.SaveChangesAsync(cancellationToken);
        if (record is { ScheduledTime: not null, PlanItemId: { } itemId })
        {
            await PromoteAsync(
                database, patientId, itemId, record.ScheduledDate!.Value, record.ScheduledTime, cancellationToken);
        }

        await transaction.CommitAsync(cancellationToken);
    }

    private static async Task<Role[]> LockForChangeAsync(
        ZelarDbContext database, Guid userId, Guid patientId, CancellationToken cancellationToken)
    {
        await PatientAccess.LockAsync(database, userId, patientId, Permission.RecordCare, cancellationToken);
        await PatientAccess.RequireConsentAsync(database, patientId, cancellationToken);
        return await PatientAccess.RolesAsync(database, userId, patientId, cancellationToken);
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
            : throw new ApiError(409, "id_in_use", "Não foi possível usar este identificador.");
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
        Role[] roles, DateTimeOffset now, CancellationToken cancellationToken) => new()
        {
            Id = draft.Id,
            PatientId = patientId,
            AuthorUserId = userId,
            PlanItemId = dose?.ItemId,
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
            PlanVersion = draft.PlanVersion,
            Via = AuditVia.Form,
            OffShift = !await ShiftRules.IsOnShiftAsync(database, userId, patientId, entry.At, cancellationToken),
            ByFamily = roles is [Role.Family],
        };

    /// <summary>Marca o registro novo e, na dose dupla, os outros da mesma dose.</summary>
    private static async Task MarkAsync(
        ZelarDbContext database, CareRecord record, Dose? dose, List<CareRecord> others, string? overLimitReason,
        CancellationToken cancellationToken)
    {
        record.IsDuplicate = others.Count > 0;
        if (record is { IsDuplicate: true, Type: RecordType.Medication })
        {
            foreach (var marked in others.Append(record))
            {
                marked.Flags = [.. marked.Flags.Union([RecordFlag.PossibleDoubleDose])];
            }
        }

        if (dose is null || !await IsOverLimitAsync(database, record, dose.Plan, cancellationToken))
        {
            return;
        }

        if (string.IsNullOrWhiteSpace(overLimitReason))
        {
            throw new ApiError(409, "as_needed_limit", "O máximo de doses em 24 horas já foi atingido.");
        }

        record.OverLimitReason = overLimitReason;
        record.Flags = [.. record.Flags, RecordFlag.OverLimit];
    }

    /// <summary>A correção que passa do máximo não pede justificativa: marca o registro, se ainda não marcado.</summary>
    private static async Task<bool> FlagOverLimitAsync(
        ZelarDbContext database, CareRecord record, CancellationToken cancellationToken)
    {
        if (record is not { PlanItemId: { } itemId, ScheduledTime: null }
            || record.Flags.Contains(RecordFlag.OverLimit))
        {
            return false;
        }

        var item = await FindItemAsync(database, record.PatientId, itemId, cancellationToken);
        if (!await IsOverLimitAsync(database, record, PlanAt(item, record.At), cancellationToken))
        {
            return false;
        }

        record.Flags = [.. record.Flags, RecordFlag.OverLimit];
        return true;
    }

    private static async Task<PlanItem> FindItemAsync(
        ZelarDbContext database, Guid patientId, Guid itemId, CancellationToken cancellationToken) =>
        await database.PlanItems
            .Include(item => item.Versions)
            .SingleOrDefaultAsync(item => item.Id == itemId && item.PatientId == patientId, cancellationToken)
        ?? throw ApiError.NotFound();

    private static PlanData PlanAt(PlanItem item, DateTimeOffset at) =>
        PlanQueries.Read(item.Kind, PlanRules.InForceOrFirst(item.Versions, at).Data);

    private static async Task<Dose> FindDoseAsync(
        ZelarDbContext database, Patient patient, string taskId, DateTimeOffset at,
        CancellationToken cancellationToken)
    {
        var (itemId, date, time) = RecordRules.ParseTaskId(taskId);
        var item = await FindItemAsync(database, patient.Id, itemId, cancellationToken);
        // A folga de um dia é da dose da meia-noite dada pouco antes.
        if (date > PatientTime.ToDate(at, patient.TimeZone).AddDays(1)
            || (time is { } scheduled && !DayTasks.HasTime(item, date, scheduled)))
        {
            throw RecordRules.Invalid();
        }

        var instant = time is null ? at : PatientTime.ToInstant(date, time.Value, patient.TimeZone);
        var plan = PlanAt(item, instant);
        // Sem hora, só "se necessário": do contrário a dose escaparia do índice que a torna única.
        return time is not null || plan is MedicationData { Schedule: AsNeeded }
            ? new(itemId, date, time, plan)
            : throw RecordRules.Invalid();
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

    private static bool IsTaken(RecordStatus status) => status is RecordStatus.Done or RecordStatus.Partial;

    /// <summary>Se alguma janela de 24 horas que contém este "se necessário" passa do máximo.</summary>
    private static async Task<bool> IsOverLimitAsync(
        ZelarDbContext database, CareRecord record, PlanData plan, CancellationToken cancellationToken)
    {
        if (record.ScheduledTime is not null || plan is not MedicationData { Schedule: AsNeeded asNeeded }
            || !IsTaken(record.Status))
        {
            return false;
        }

        var day = TimeSpan.FromHours(24);
        var (from, to) = (record.At - day, record.At + day);
        var others = await database.CareRecords
            .Where(other => other.PatientId == record.PatientId && other.PlanItemId == record.PlanItemId
                && other.Id != record.Id && other.DeletedAt == null
                && (other.Status == RecordStatus.Done || other.Status == RecordStatus.Partial)
                && other.At > from && other.At < to)
            .Select(other => other.At)
            .ToListAsync(cancellationToken);
        return others
            .Append(record.At)
            .Where(start => start <= record.At)
            .Any(start => others.Count(at => at >= start && at < start + day) >= asNeeded.MaxPerDay);
    }

    private static async Task PromoteAsync(
        ZelarDbContext database, Guid patientId, Guid itemId, DateOnly date, TimeOnly? time,
        CancellationToken cancellationToken)
    {
        var remaining = await ActiveDoseAsync(database, patientId, itemId, date, time, cancellationToken);
        if (remaining.Count == 0)
        {
            return;
        }

        remaining[0].IsDuplicate = false;
        if (remaining.Count == 1)
        {
            remaining[0].Flags = [.. remaining[0].Flags.Except([RecordFlag.PossibleDoubleDose])];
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
    }

    private static async Task NotifyAsync(
        ZelarDbContext database, CareRecord record, IEnumerable<CareNotice> notices,
        CancellationToken cancellationToken)
    {
        foreach (var notice in notices)
        {
            await Notifier.CareRecordedAsync(database, notice, record.PatientId, record.Id, cancellationToken);
        }
    }

    /// <summary>O que uma correção pode mudar, como fica na auditoria e no "antes".</summary>
    private static JsonObject Snapshot(CareRecord record) => new()
    {
        ["status"] = JsonSerializer.SerializeToNode(record.Status, ApiJson.Options),
        ["reason"] = record.Reason,
        ["note"] = record.Note,
        ["data"] = JsonNode.Parse(record.Data),
        ["at"] = record.At,
    };
}
