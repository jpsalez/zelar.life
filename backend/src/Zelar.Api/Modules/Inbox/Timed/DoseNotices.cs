using Zelar.Api.Common;
using Zelar.Api.Modules.Records;
using Zelar.Api.Modules.Team;

namespace Zelar.Api.Modules.Inbox;

/// <summary>Lembrete no horário e atraso no fim da tolerância, em dois passos.</summary>
public static class DoseNotices
{
    /// <summary>Do fim da tolerância até o atraso chegar também ao responsável.</summary>
    public static readonly TimeSpan Escalation = TimeSpan.FromMinutes(30);

    /// <summary>
    /// Do horário previsto até o atraso vencer: o prazo do lançamento retroativo (contrato 3.6). Vale também depois
    /// de um servidor parado.
    /// </summary>
    public static readonly TimeSpan LateLifetime = TimeSpan.FromHours(24);

    public static IEnumerable<DueNotice> Due(TimedFacts facts)
    {
        foreach (var dose in facts.UnrecordedDoses.Values)
        {
            if (dose.Type == RecordType.Medication && facts.Now < dose.Deadline && facts.IsDue(dose.At))
            {
                yield return new(
                    NoticeOf(facts, dose, InboxKind.DoseReminder, "dose_reminder", "Hora do remédio", dose.At),
                    facts.State.OnDuty());
            }

            if (LateRecipients(facts, dose) is { Length: > 0 } recipients)
            {
                var kind = dose.Type switch
                {
                    RecordType.Medication => InboxKind.LateMedication,
                    RecordType.Vitals => InboxKind.LateVitals,
                    _ => InboxKind.LateRoutine,
                };
                yield return new(
                    NoticeOf(facts, dose, kind, "late", "Item atrasado", dose.Deadline), recipients);
            }
        }
    }

    /// <summary>De plantão no fim da tolerância; 30 min depois, o responsável.</summary>
    private static Guid[] LateRecipients(TimedFacts facts, PlannedDose dose)
    {
        if (facts.Now >= dose.At + LateLifetime)
        {
            return [];
        }

        var onDuty = facts.Now >= dose.Deadline ? facts.State.OnDuty() : [];
        var responsibles = facts.Now >= dose.Deadline + Escalation
            ? facts.State.MembersWith(Role.Responsible)
            : [];
        return [.. onDuty.Union(responsibles)];
    }

    private static Notice NoticeOf(
        TimedFacts facts, PlannedDose dose, InboxKind kind, string key, string title, DateTimeOffset happenedAt)
    {
        var patient = facts.State.Patient;
        return new(
            patient.Id, kind, SubjectTypes.Dose, dose.TaskId, $"{key}:{dose.TaskId}", title,
            $"{dose.Title}, das {PatientTime.Clock(dose.At, patient.TimeZone)}", happenedAt);
    }
}
