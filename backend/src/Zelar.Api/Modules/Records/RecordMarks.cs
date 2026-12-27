using Microsoft.EntityFrameworkCore;
using Zelar.Api.Common;
using Zelar.Api.Data;
using Zelar.Api.Modules.Plan;

namespace Zelar.Api.Modules.Records;

/// <summary>A dose ou ocorrência que o registro atende, pela versão do plano que valia nela.</summary>
public record Dose(PlanItem Item, DateOnly Date, TimeOnly? Time, PlanData Plan);

/// <summary>As marcas que o servidor põe num registro.</summary>
public static class RecordMarks
{
    public static async Task MarkAsync(
        ZelarDbContext database, CareRecord record, Dose? dose, List<CareRecord> others, string? overLimitReason,
        RecordOrigin origin, CancellationToken cancellationToken)
    {
        record.IsDuplicate = others.Count > 0;
        MarkPlanChanged(record, dose);
        MarkClock(record, origin);
        await MarkOverLimitAsync(database, record, dose, overLimitReason, origin, cancellationToken);
    }

    /// <summary>Põe ou tira a marca de dose dupla; o app baixa de novo o que mudou.</summary>
    public static void MarkDoubleDose(CareRecord record, bool doubled, DateTimeOffset now)
    {
        if (record.Flags.Contains(RecordFlag.PossibleDoubleDose) == doubled)
        {
            return;
        }

        record.Flags = doubled
            ? [.. record.Flags, RecordFlag.PossibleDoubleDose]
            : [.. record.Flags.Except([RecordFlag.PossibleDoubleDose])];
        record.UpdatedAt = now;
    }

    /// <summary>
    /// O item mudou depois da versão que o aparelho tinha, e a mudança já valia quando o registro chegou: quem
    /// lançou sem internet não a viu, mesmo que o fato seja anterior a ela.
    /// </summary>
    private static void MarkPlanChanged(CareRecord record, Dose? dose)
    {
        var seenBy = record.At > record.ReceivedAt ? record.At : record.ReceivedAt;
        if (dose is not null && PlanRules.InForce(dose.Item.Versions, seenBy)?.PlanVersion > record.PlanVersion)
        {
            AddFlag(record, RecordFlag.PlanChanged);
        }
    }

    private static void MarkClock(CareRecord record, RecordOrigin origin)
    {
        if (RecordRules.IsClockOff(origin.DeviceTime, record.CreatedAt, record.ReceivedAt))
        {
            AddFlag(record, RecordFlag.CheckTime);
        }
    }

    private static async Task MarkOverLimitAsync(
        ZelarDbContext database, CareRecord record, Dose? dose, string? overLimitReason, RecordOrigin origin,
        CancellationToken cancellationToken)
    {
        if (dose is null || !await IsOverLimitAsync(database, record, dose.Plan, cancellationToken))
        {
            return;
        }

        var justified = !string.IsNullOrWhiteSpace(overLimitReason);
        if (!justified && !origin.FromOutbox)
        {
            throw new ApiError(409, "as_needed_limit", "O máximo de doses em 24 horas já foi atingido.");
        }

        record.OverLimitReason = justified ? overLimitReason : null;
        AddFlag(record, RecordFlag.OverLimit);
    }

    private static void AddFlag(CareRecord record, RecordFlag flag) =>
        record.Flags = [.. record.Flags.Union([flag])];

    /// <summary>A correção que passa do máximo não pede justificativa: marca o registro, se ainda não marcado.</summary>
    public static async Task<bool> FlagOverLimitAsync(
        ZelarDbContext database, CareRecord record, CancellationToken cancellationToken)
    {
        if (record is not { PlanItemId: { } itemId, ScheduledTime: null }
            || record.Flags.Contains(RecordFlag.OverLimit))
        {
            return false;
        }

        var item = await PlanQueries.ItemAsync(database, record.PatientId, itemId, cancellationToken);
        if (!await IsOverLimitAsync(database, record, PlanQueries.At(item, record.At), cancellationToken))
        {
            return false;
        }

        AddFlag(record, RecordFlag.OverLimit);
        return true;
    }

    public static bool IsTaken(RecordStatus status) => status is RecordStatus.Done or RecordStatus.Partial;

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
}
