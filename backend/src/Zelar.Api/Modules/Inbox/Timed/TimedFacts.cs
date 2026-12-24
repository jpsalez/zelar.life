using Zelar.Api.Common;
using Zelar.Api.Modules.Records;
using Zelar.Api.Modules.Shifts;
using Zelar.Api.Modules.Team;

namespace Zelar.Api.Modules.Inbox;

/// <summary>Um aviso que já deveria existir e para quem.</summary>
public record DueNotice(Notice Notice, IReadOnlyCollection<Guid> Recipients);

/// <summary>O estado de um paciente num instante, já com o que se calcula dele uma vez só.</summary>
public record TimedFacts(
    PatientState State, DateTimeOffset Now, IReadOnlyDictionary<string, PlannedDose> UnrecordedDoses,
    IReadOnlyList<TimeRange> Vacancies)
{
    /// <summary>Depois disso o gatilho é velho: um servidor parado não despeja avisos (06-avisos, 4.2.10).</summary>
    private static readonly TimeSpan Recovery = TimeSpan.FromHours(2);

    /// <summary>A janela mais a tolerância passam de 24 h; três dias cobrem as duas com folga.</summary>
    private static readonly TimeSpan DoseLookBack = TimeSpan.FromDays(3);

    /// <summary>O gatilho acabou de acontecer.</summary>
    public bool IsDue(DateTimeOffset trigger) => Now >= trigger && Now - trigger < Recovery;

    public static TimedFacts From(PatientState state, DateTimeOffset now) =>
        new(state, now, DosesOf(state, now), VacanciesOf(state, now));

    /// <summary>As previstas até agora, sem registro e de item ainda ativo.</summary>
    private static Dictionary<string, PlannedDose> DosesOf(PatientState state, DateTimeOffset now)
    {
        if (!state.IsActive)
        {
            return [];
        }

        var recorded = state.Records
            .Where(record => record.ScheduledTime is not null)
            .Select(record => CareRecordResponse.TaskIdOf(
                record.PlanItemId!.Value, record.ScheduledDate!.Value, record.ScheduledTime))
            .ToHashSet();
        var active = state.Items.Where(item => DayTasks.IsActiveAt(item, now)).ToList();
        return DayTasks.Doses(active, now - DoseLookBack, now, state.Patient.TimeZone)
            .Where(dose => !recorded.Contains(dose.TaskId))
            .ToDictionary(dose => dose.TaskId);
    }

    /// <summary>Os horários vagos que ainda vão começar; só interessam a quem tem cuidador.</summary>
    private static TimeRange[] VacanciesOf(PatientState state, DateTimeOffset now)
    {
        if (!state.IsActive || state.MembersWith(Role.Caregiver).Length == 0)
        {
            return [];
        }

        var today = PatientTime.ToDate(now, state.Patient.TimeZone);
        var gaps = Coverage.Gaps(
            state.Windows, [.. state.Shifts.Select(shift => shift.PeriodAt(now))], today, today.AddDays(Coverage.UpcomingDays),
            state.Patient.TimeZone);
        return Coverage.Upcoming(gaps, now, state.Patient.TimeZone);
    }
}
