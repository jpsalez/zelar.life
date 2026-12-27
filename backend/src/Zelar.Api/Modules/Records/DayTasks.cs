using System.Text.Json;
using Zelar.Api.Common;
using Zelar.Api.Modules.Patients;
using Zelar.Api.Modules.Plan;

namespace Zelar.Api.Modules.Records;

/// <summary>Uma dose ou ocorrência com hora, como o plano a prevê.</summary>
/// <param name="Deadline">O fim da janela ou o horário, mais a tolerância (contrato 3.3).</param>
public record PlannedDose(string TaskId, string Title, RecordType Type, DateTimeOffset At, DateTimeOffset Deadline);

/// <summary>As tarefas do dia não são gravadas: saem das versões do plano e dos registros.</summary>
public static class DayTasks
{
    private static readonly TimeSpan Day = TimeSpan.FromHours(24);

    private record Slot(PlanItem Item, PlanItemVersion Version, PlanData Data, TimeOnly? Time, DateTimeOffset At);

    /// <param name="records">Os do dia e os de "se necessário" desde <see cref="AsNeededSince"/>.</param>
    public static CareTask[] Generate(
        IReadOnlyCollection<PlanItem> items, IReadOnlyCollection<CareRecord> records,
        RecordContext context, DateOnly date, string timeZone, DateTimeOffset now)
    {
        var active = records.Where(record => record.DeletedAt is null).ToArray();
        var doses = MainFirst(active.Where(record => record.ScheduledDate == date && record.ScheduledTime is not null))
            .ToLookup(record => (ItemId: record.PlanItemId!.Value, Time: record.ScheduledTime!.Value));
        var planned = items.SelectMany(item => Planned(item, date, timeZone)).ToList();
        var plannedDoses = planned.Select(slot => (slot.Item.Id, slot.Time!.Value)).ToHashSet();
        var removed = doses
            .Where(dose => !plannedDoses.Contains(dose.Key))
            .Select(dose => Removed(
                items.Single(item => item.Id == dose.Key.ItemId), date, dose.Key.Time, timeZone));
        var dayStart = PatientTime.ToInstant(date, TimeOnly.MinValue, timeZone);
        var dayEnd = PatientTime.ToInstant(date.AddDays(1), TimeOnly.MinValue, timeZone).AddTicks(-1);
        // Sem hora prevista, "se necessário" vale pelo plano de agora, ou do fim do dia consultado.
        var reference = now >= dayStart && now < dayEnd ? now : dayEnd;

        return
        [
            .. planned.Concat(removed)
                .OrderBy(slot => slot.At)
                .Select(slot => ToTask(slot, [.. doses[(slot.Item.Id, slot.Time!.Value)]])),
            .. items.Select(item => AsNeededSlot(item, date, reference))
                .OfType<Slot>()
                .Select(slot => ToTask(slot, []) with { AsNeeded = State(slot, active, now) }),
        ];

        CareTask ToTask(Slot slot, CareRecord[] dose)
        {
            var (item, version, data, time, at) = slot;
            var medication = data as MedicationData;
            var routine = data as RoutineItemData;
            var window = routine?.Timing as TimeWindow;
            var tolerance = data.LateToleranceMinutes!.Value;
            var responses = dose
                .Select(record => CareRecordResponse.From(record, context))
                .ToArray();
            var status = StatusOf(dose);
            return new(
                CareRecordResponse.TaskIdOf(item.Id, date, time),
                medication is null ? TaskKind.Routine
                    : medication.Schedule is AsNeeded ? TaskKind.AsNeeded : TaskKind.Medication,
                RecordTypeOf(data),
                // O que foi registrado mantém o título da época.
                dose.FirstOrDefault()?.Title ?? PlanText.Title(data),
                medication?.Notes ?? routine?.Instructions,
                time is null ? null : TimeText.Format(time), window?.To, tolerance,
                medication?.Route == MedicationRoute.Injectable, version.PlanVersion,
                status is null ? "pending" : JsonNamingPolicy.CamelCase.ConvertName(status.Value.ToString()),
                time is not null && dose.Length == 0 && now > DeadlineOf(data, date, at, timeZone),
                responses.FirstOrDefault(), [.. responses.Skip(1)], null);
        }
    }

    /// <summary>O registro principal vem primeiro; os duplicados, na ordem em que chegaram.</summary>
    public static IEnumerable<CareRecord> MainFirst(IEnumerable<CareRecord> records) =>
        records.OrderBy(record => record.IsDuplicate).ThenBy(record => record.ReceivedAt);

    /// <summary>A situação de uma dose pelos registros dela, o principal primeiro; nula sem nenhum.</summary>
    public static RecordStatus? StatusOf(IReadOnlyCollection<CareRecord> dose) => Deciding(dose)?.Status;

    /// <summary>O registro que dá a situação: um feito, se houver, senão o principal.</summary>
    public static CareRecord? Deciding(IReadOnlyCollection<CareRecord> dose) =>
        dose.FirstOrDefault(record => record.Status == RecordStatus.Done) ?? dose.FirstOrDefault();

    /// <summary>As doses previstas num intervalo, inclusive nas pontas, em ordem.</summary>
    public static IEnumerable<PlannedDose> Doses(
        IReadOnlyCollection<PlanItem> items, DateTimeOffset start, DateTimeOffset end, string timeZone)
    {
        var (first, last) = (PatientTime.ToDate(start, timeZone), PatientTime.ToDate(end, timeZone));
        return
            from number in Enumerable.Range(first.DayNumber, Math.Max(0, last.DayNumber - first.DayNumber + 1))
            let date = DateOnly.FromDayNumber(number)
            from item in items
            from slot in Planned(item, date, timeZone)
            where slot.At >= start && slot.At <= end
            orderby slot.At
            select new PlannedDose(
                CareRecordResponse.TaskIdOf(item.Id, date, slot.Time), PlanText.Title(slot.Data),
                RecordTypeOf(slot.Data), slot.At, DeadlineOf(slot.Data, date, slot.At, timeZone));
    }

    /// <summary>Se o item vale no instante: nem suspenso, nem excluído, nem por começar.</summary>
    public static bool IsActiveAt(PlanItem item, DateTimeOffset at) =>
        PlanRules.InForce(item.Versions, at) is { } version && IsActive(version);

    public static RecordType RecordTypeOf(PlanData data) => data is RoutineItemData routine
        ? Enum.Parse<RecordType>(routine.Type.ToString())
        : RecordType.Medication;

    /// <summary>
    /// Se alguma versão do item previu a dose: o horário naquele dia ou, sem hora, "se necessário". Vale também a
    /// versão que já mudou, porque o aparelho sem internet segue a que tinha.
    /// </summary>
    public static bool HasDose(PlanItem item, DateOnly date, TimeOnly? time) => item.Versions.Any(version =>
    {
        var data = PlanQueries.Read(item.Kind, version.Data);
        return time is { } scheduled
            ? Times(version, data, date).Contains(scheduled)
            : data is MedicationData { Schedule: AsNeeded };
    });

    /// <summary>Desde quando uma dose "se necessário" ainda conta: 24 h ou o maior intervalo mínimo.</summary>
    public static DateTimeOffset AsNeededSince(IEnumerable<PlanItem> items, DateTimeOffset now)
    {
        var intervals = items
            .Where(item => item.Kind == PlanItemKind.Medication)
            .SelectMany(item => item.Versions)
            .Select(version => ((MedicationData)PlanQueries.Read(PlanItemKind.Medication, version.Data)).Schedule)
            .OfType<AsNeeded>()
            .Select(schedule => TimeSpan.FromHours(schedule.MinIntervalHours));
        return now - intervals.Append(Day).Max();
    }

    /// <summary>Cada horário vale pela versão em vigor no instante dele.</summary>
    private static IEnumerable<Slot> Planned(PlanItem item, DateOnly date, string timeZone) =>
        from version in item.Versions
        let data = PlanQueries.Read(item.Kind, version.Data)
        from time in Times(version, data, date)
        let at = PatientTime.ToInstant(date, time, timeZone)
        // A de um dia só vale pela última versão, mesmo adicionada depois da hora.
        where IsActive(version) && version == (PlanRules.OnceDate(data) is null
            ? PlanRules.InForce(item.Versions, at)
            : PlanRules.Latest(item.Versions))
        select new Slot(item, version, data, time, at);

    /// <summary>
    /// O horário registrado que saiu do plano, com os dados da última versão que o teve, preferindo as que chegaram a
    /// valer; o título é o do registro.
    /// </summary>
    private static Slot Removed(PlanItem item, DateOnly date, TimeOnly time, string timeZone)
    {
        var at = PatientTime.ToInstant(date, time, timeZone);
        var version = item.Versions.MaxBy(version => (
            version.SupersededAt is null,
            Times(version, PlanQueries.Read(item.Kind, version.Data), date).Contains(time),
            version.EffectiveFrom <= at, version.EffectiveFrom, version.PlanVersion))!;
        return new(item, version, PlanQueries.Read(item.Kind, version.Data), time, at);
    }

    private static Slot? AsNeededSlot(PlanItem item, DateOnly date, DateTimeOffset at) =>
        PlanRules.InForce(item.Versions, at) is { } version && IsActive(version)
        && PlanQueries.Read(item.Kind, version.Data) is MedicationData { Schedule: AsNeeded } medication
        && !IsOver(medication, date)
            ? new(item, version, medication, null, at)
            : null;

    private static AsNeededState State(Slot slot, IEnumerable<CareRecord> records, DateTimeOffset now)
    {
        var schedule = (AsNeeded)((MedicationData)slot.Data).Schedule;
        var taken = records
            .Where(record => record.PlanItemId == slot.Item.Id
                && record.Status is RecordStatus.Done or RecordStatus.Partial)
            .Select(record => record.At)
            .ToList();
        return new(
            taken.Count(at => at > now - Day), schedule.MaxPerDay, schedule.MinIntervalHours,
            taken.Count == 0 ? null : taken.Max().AddHours(schedule.MinIntervalHours));
    }

    private static DateTimeOffset DeadlineOf(PlanData data, DateOnly date, DateTimeOffset at, string timeZone)
    {
        var end = data is RoutineItemData { Timing: TimeWindow window } ? WindowEnd(window, date, timeZone) : at;
        return end.AddMinutes(data.LateToleranceMinutes!.Value);
    }

    // A exclusão é uma versão que mantém a situação anterior.
    private static bool IsActive(PlanItemVersion version) =>
        version is { Status: PlanItemStatus.Active, Action: not PlanAction.Deleted };

    private static bool IsOver(MedicationData medication, DateOnly date) =>
        medication.Duration is Period period && date > period.Until;

    /// <summary>Os horários previstos de uma versão numa data local.</summary>
    private static IEnumerable<TimeOnly> Times(PlanItemVersion version, PlanData data, DateOnly date) => data switch
    {
        RoutineItemData routine when Falls(routine.Recurrence, date) =>
            [Parse(routine.Timing is TimeWindow window ? window.From : ((FixedTime)routine.Timing).Time)],
        MedicationData medication when Falls(medication.Days, date) && !IsOver(medication, date) =>
            medication.Schedule switch
            {
                FixedTimes fixedTimes => fixedTimes.Times.Select(Parse),
                Interval interval => IntervalTimes(
                    version.AnchorDate!.Value.ToDateTime(Parse(interval.StartsAt)),
                    TimeSpan.FromHours(interval.EveryHours), date),
                _ => [],
            },
        _ => [],
    };

    /// <summary>Âncora + k × intervalo, no relógio do paciente, atravessando a meia-noite.</summary>
    private static IEnumerable<TimeOnly> IntervalTimes(DateTime anchor, TimeSpan every, DateOnly date)
    {
        var start = date.ToDateTime(TimeOnly.MinValue);
        var skipped = Math.Max(0, (long)Math.Ceiling((start - anchor) / every));
        for (var at = anchor + skipped * every; at < start.AddDays(1); at += every)
        {
            yield return TimeOnly.FromDateTime(at);
        }
    }

    private static bool Falls(Days days, DateOnly date) => days switch
    {
        Weekdays weekdays => weekdays.Days.Contains((int)date.DayOfWeek),
        Once once => date == once.Date,
        EveryNDays everyNDays => date >= everyNDays.From
            && (date.DayNumber - everyNDays.From.DayNumber) % everyNDays.Every == 0,
        _ => true,
    };

    private static DateTimeOffset WindowEnd(TimeWindow window, DateOnly date, string timeZone)
    {
        var (from, to) = (Parse(window.From), Parse(window.To));
        return PatientTime.ToInstant(to < from ? date.AddDays(1) : date, to, timeZone);
    }

    private static TimeOnly Parse(string time) => TimeText.Parse(time)!.Value;
}
