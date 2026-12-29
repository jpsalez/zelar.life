using Zelar.Api.Common;
using Zelar.Api.Modules.Records;
using Zelar.Api.Modules.Shifts;

namespace Zelar.Api.Modules.Inbox;

/// <summary>
/// O próximo instante em que o relógio, sozinho, pode criar ou vencer um aviso ou mudar um turno. Um marco novo nas
/// regras por horário precisa entrar aqui; esquecido, o efeito dele atrasa até <see cref="Longest"/>.
/// </summary>
public static class NextCheck
{
    /// <summary>
    /// O teto cobre o que anda por dia (a semana de horários vagos, a série que cresce) e é a rede de segurança.
    /// </summary>
    public static readonly TimeSpan Longest = TimeSpan.FromHours(6);

    public static DateTimeOffset Of(TimedFacts facts) =>
        Doses(facts).Concat(Shifts(facts)).Concat(Vacancies(facts)).Concat(PlanChanges(facts))
            .Append(Summary(facts))
            .Append(facts.Now + Longest)
            .Where(at => at > facts.Now)
            .Min();

    private static IEnumerable<DateTimeOffset> Doses(TimedFacts facts) =>
        DayTasks.Doses(
                facts.State.Items, facts.Now - TimedFacts.DoseLookBack, facts.Now + Longest,
                facts.State.Patient.TimeZone)
            .SelectMany(dose => new[]
            {
                dose.At, dose.Deadline, dose.Deadline + DoseNotices.Escalation, dose.At + DoseNotices.LateLifetime,
            });

    private static IEnumerable<DateTimeOffset> Shifts(TimedFacts facts)
    {
        foreach (var shift in facts.State.Shifts)
        {
            if (shift is { StartedAt: { } startedAt, EndedAt: null })
            {
                yield return ShiftRules.ForgottenAt(shift, startedAt);
            }

            if (shift is { StartedAt: null, PlannedStart: { } start, PlannedEnd: { } end })
            {
                yield return start - ShiftNotices.CaregiverConfirmation;
                yield return start - ShiftNotices.ResponsibleConfirmation;
                yield return start - ShiftNotices.Reminder;
                yield return start;
                yield return start + ShiftNotices.LateStart;
                yield return end;
            }
        }
    }

    private static IEnumerable<DateTimeOffset> Vacancies(TimedFacts facts) =>
        facts.Vacancies.SelectMany(gap => new[] { gap.Start - ShiftNotices.VacancyNotice, gap.Start });

    private static IEnumerable<DateTimeOffset> PlanChanges(TimedFacts facts) =>
        facts.State.Items.SelectMany(item => item.Versions).Select(version => version.EffectiveFrom);

    private static DateTimeOffset Summary(TimedFacts facts)
    {
        var timeZone = facts.State.Patient.TimeZone;
        return PatientTime.ToInstant(PatientTime.ToDate(facts.Now, timeZone), DailySummary.Time, timeZone);
    }
}
