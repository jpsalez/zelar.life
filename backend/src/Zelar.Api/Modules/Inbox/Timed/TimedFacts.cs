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
        var createdAt = active.ToDictionary(item => item.Id, item => item.CreatedAt);
        return DayTasks.Doses(active, now - DoseLookBack, now, state.Patient.TimeZone)
            // A tarefa adicionada já fora do prazo não nasce cobrando atraso.
            .Where(dose => !recorded.Contains(dose.TaskId)
                && dose.Deadline >= createdAt[RecordRules.ParseTaskId(dose.TaskId).ItemId])
            .ToDictionary(dose => dose.TaskId);
    }

    /// <summary>Os horários vagos que ainda vão começar; uma pessoa só não tem a quem pedir.</summary>
    private static TimeRange[] VacanciesOf(PatientState state, DateTimeOffset now)
    {
        if (!state.IsActive || state.Members.Length < 2)
        {
            return [];
        }

        var today = PatientTime.ToDate(now, state.Patient.TimeZone);
        var gaps = Coverage.Gaps(
            state.Patient, state.Windows, [.. state.Shifts.Select(shift => shift.PeriodAt(now))], today,
            today.AddDays(Coverage.UpcomingDays));
        return Coverage.Upcoming(gaps, now, state.Patient.TimeZone);
    }
}
