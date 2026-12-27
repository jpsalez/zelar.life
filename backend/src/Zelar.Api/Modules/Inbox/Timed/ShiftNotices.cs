using Zelar.Api.Modules.Shifts;
using Zelar.Api.Modules.Team;

namespace Zelar.Api.Modules.Inbox;

/// <summary>Sem confirmação, lembrete de 1 h, turno não iniciado e turno vago.</summary>
public static class ShiftNotices
{
    public static readonly TimeSpan LateStart = TimeSpan.FromMinutes(30);
    private static readonly TimeSpan CaregiverConfirmation = TimeSpan.FromHours(24);
    private static readonly TimeSpan ResponsibleConfirmation = TimeSpan.FromHours(12);
    private static readonly TimeSpan Reminder = TimeSpan.FromHours(1);
    private static readonly TimeSpan VacancyNotice = TimeSpan.FromHours(24);

    public static IEnumerable<DueNotice> Due(TimedFacts facts) =>
        !facts.State.IsActive
            ? []
            : facts.State.Shifts
                .Where(shift => shift.StartedAt is null && facts.State.IsMember(shift.UserId))
                .SelectMany(shift => Of(facts, shift))
                .Concat(Vacant(facts));

    /// <summary>O assunto do vago é o paciente e o início, de onde a ação "Me prontifico" tira o horário.</summary>
    public static string VacancyId(Guid patientId, DateTimeOffset start) => $"{patientId}:{start.ToUnixTimeSeconds()}";

    public static DateTimeOffset VacancyStart(string subjectId) =>
        DateTimeOffset.FromUnixTimeSeconds(long.Parse(subjectId[(subjectId.IndexOf(':') + 1)..]));

    private static IEnumerable<DueNotice> Of(TimedFacts facts, Shift shift)
    {
        var (now, start) = (facts.Now, shift.PlannedStart!.Value);
        if (shift.ConfirmedAt is null && now < start)
        {
            foreach (var notice in Unconfirmed(facts, shift))
            {
                yield return notice;
            }
        }

        if (now >= start - Reminder && now < start)
        {
            yield return new(
                NoticeOf(
                    shift, facts, InboxKind.ShiftReminder, "shift_reminder", "Seu turno começa em breve",
                    SubjectTypes.ShiftStart),
                [shift.UserId]);
        }

        if (now < shift.PlannedEnd && facts.IsDue(start + LateStart))
        {
            var notice = NoticeOf(
                shift, facts, InboxKind.LateShiftStart, "late_shift_start", "Turno não iniciado",
                SubjectTypes.ShiftStart);
            yield return new(notice, [shift.UserId]);
            yield return new(notice with { Pending = false }, OtherResponsibles(facts, shift));
        }
    }

    private static IEnumerable<DueNotice> Unconfirmed(TimedFacts facts, Shift shift)
    {
        var start = shift.PlannedStart!.Value;
        var notice = NoticeOf(
            shift, facts, InboxKind.ShiftUnconfirmed, "shift_unconfirmed", "Turno sem confirmação");
        // Escalado a menos de 24 h, o aviso de "Plantão escalado" já está pedindo a resposta.
        var mark = start - CaregiverConfirmation;
        if (facts.Now >= mark && shift.UpdatedAt <= mark)
        {
            yield return new(notice, [shift.UserId]);
        }

        if (facts.Now >= start - ResponsibleConfirmation)
        {
            yield return new(notice with { Pending = false }, OtherResponsibles(facts, shift));
        }
    }

    private static IEnumerable<DueNotice> Vacant(TimedFacts facts)
    {
        var patient = facts.State.Patient;
        foreach (var vacancy in facts.Vacancies.Where(gap => gap.Start - facts.Now < VacancyNotice))
        {
            var id = VacancyId(patient.Id, vacancy.Start);
            yield return new(
                new(patient.Id, InboxKind.ShiftVacant, SubjectTypes.ShiftVacancy, id, $"shift_vacant:{id}",
                    "Turno vago", ShiftRules.Label(vacancy, patient.TimeZone), facts.Now),
                facts.State.ProfessionalsOrResponsibles());
        }
    }

    private static Guid[] OtherResponsibles(TimedFacts facts, Shift shift) =>
        [.. facts.State.MembersWith(Role.Responsible).Where(userId => userId != shift.UserId)];

    private static Notice NoticeOf(
        Shift shift, TimedFacts facts, InboxKind kind, string key, string title,
        string subjectType = SubjectTypes.Shift) => new(
        shift.PatientId, kind, subjectType, shift.Id.ToString(), $"{key}:{shift.Id}", title,
        ShiftRules.Label(shift.PeriodAt(facts.Now), facts.State.Patient.TimeZone), facts.Now);
}
