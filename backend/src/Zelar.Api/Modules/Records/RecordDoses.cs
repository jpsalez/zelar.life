using Microsoft.EntityFrameworkCore;
using Zelar.Api.Common;
using Zelar.Api.Data;
using Zelar.Api.Modules.Inbox;
using Zelar.Api.Modules.Patients;
using Zelar.Api.Modules.Plan;

namespace Zelar.Api.Modules.Records;

/// <summary>A dose de um registro e os outros registros dela. Chamado com o paciente travado.</summary>
public static class RecordDoses
{
    public static async Task<Dose?> DoseOfAsync(
        ZelarDbContext database, Patient patient, string? taskId, RecordType type, DateTimeOffset at,
        CancellationToken cancellationToken)
    {
        if (taskId is null)
        {
            return null;
        }

        var dose = await FindDoseAsync(database, patient, taskId, at, cancellationToken);
        return type == DayTasks.RecordTypeOf(dose.Plan) ? dose : throw RecordRules.Invalid();
    }

    /// <summary>Os já ativos na mesma dose; sem permissão para duplicar, recusa mostrando o que existe.</summary>
    public static async Task<List<CareRecord>> OtherRecordsAsync(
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

    public static async Task PromoteAsync(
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
}
