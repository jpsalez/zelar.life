using Zelar.Api.Common;
using Zelar.Api.Modules.Patients;
using Zelar.Api.Modules.Records;
using Zelar.Api.Modules.Shifts;

namespace Zelar.Api.Modules.Inbox;

/// <summary>Os avisos que o tempo, ou uma mudança no plano ou na escala, deixaram sem sentido.</summary>
public static class StaleNotices
{
    /// <summary>Os tipos que podem caducar sozinhos.</summary>
    public static readonly InboxKind[] Kinds =
    [
        InboxKind.DoseReminder, InboxKind.LateMedication, InboxKind.LateRoutine, InboxKind.LateVitals,
        InboxKind.ShiftAssigned, InboxKind.ShiftChanged, InboxKind.ShiftUnconfirmed, InboxKind.ShiftReminder,
        InboxKind.LateShiftStart, InboxKind.ShiftVacant,
    ];

    public static InboxItem[] Of(TimedFacts facts) =>
        [.. facts.State.Open.Where(item => IsStale(facts, item))];

    private static bool IsStale(TimedFacts facts, InboxItem item) => item.Kind switch
    {
        InboxKind.DoseReminder => !facts.UnrecordedDoses.TryGetValue(item.SubjectId, out var dose)
            || facts.Now >= dose.Deadline,
        InboxKind.LateMedication or InboxKind.LateRoutine or InboxKind.LateVitals => !IsItemActive(facts, item)
            || facts.Now >= ScheduledAt(facts, item) + DoseNotices.LateLifetime,
        InboxKind.ShiftVacant => facts.Vacancies.All(
            gap => ShiftNotices.VacancyId(item.PatientId, gap.Start) != item.SubjectId),
        InboxKind.ShiftReminder => !IsPending(facts, item, shift => shift.PlannedStart + ShiftNotices.LateStart),
        InboxKind.LateShiftStart => !IsPending(facts, item, shift => shift.PlannedEnd),
        _ when item.SubjectType == SubjectTypes.ShiftSeries =>
            !facts.State.UnansweredSeries.Contains(Guid.Parse(item.SubjectId)),
        _ => !IsPending(facts, item, shift => shift.PlannedStart),
    };

    private static bool IsItemActive(TimedFacts facts, InboxItem item)
    {
        var itemId = Guid.Parse(item.SubjectId.Split('|')[0]);
        return facts.State.IsActive && facts.State.Items.Any(
            planItem => planItem.Id == itemId && DayTasks.IsActiveAt(planItem, facts.Now));
    }

    private static DateTimeOffset ScheduledAt(TimedFacts facts, InboxItem item)
    {
        var parts = item.SubjectId.Split('|');
        return PatientTime.ToInstant(
            RecordRules.ParseDate(parts[1]), TimeText.Parse(parts[2])!.Value, facts.State.Patient.TimeZone);
    }

    /// <summary>O turno segue na escala, sem começar, e ainda não chegou a <paramref name="until"/>.</summary>
    private static bool IsPending(TimedFacts facts, InboxItem item, Func<Shift, DateTimeOffset?> until) =>
        facts.State.Shifts.Any(shift => shift.Id == Guid.Parse(item.SubjectId) && shift.StartedAt is null
            && facts.Now < until(shift));
}
