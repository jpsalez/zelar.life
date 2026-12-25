using Zelar.Api.Common;
using Zelar.Api.Modules.Records;
using Zelar.Api.Modules.Shifts;

namespace Zelar.Api.Modules.Inbox;

/// <summary>
/// O resumo das 20 h, montado por regra: só números e horários, sem relatos nem nomes (contrato 5.5 e 9.3a).
/// Sai no mesmo dia, mesmo que o servidor tenha ficado parado às 20 h.
/// </summary>
public static class DailySummary
{
    private static readonly TimeOnly Time = new(20, 0);

    public static IEnumerable<DueNotice> Due(TimedFacts facts)
    {
        var patient = facts.State.Patient;
        var today = PatientTime.ToDate(facts.Now, patient.TimeZone);
        var at = PatientTime.ToInstant(today, Time, patient.TimeZone);
        if (!facts.State.IsActive || facts.Now < at || patient.CreatedAt > at)
        {
            yield break;
        }

        var id = $"{patient.Id}:{today:yyyy-MM-dd}";
        yield return new(
            new(patient.Id, InboxKind.DailySummary, SubjectTypes.DailySummary, id, $"daily_summary:{id}",
                "Resumo do dia", Detail(facts, today, at), at),
            [.. facts.State.Members.Select(member => member.UserId)]);
    }

    private static string Detail(TimedFacts facts, DateOnly today, DateTimeOffset at)
    {
        var dayStart = PatientTime.ToInstant(today, TimeOnly.MinValue, facts.State.Patient.TimeZone);
        string?[] lines =
        [
            Tasks(facts.State, dayStart, at),
            Incidents(facts.State, dayStart),
            Vacancies(facts),
            Supplies(facts.State, at),
        ];
        var detail = string.Join('\n', lines.OfType<string>());
        return detail.Length > 0 ? detail : "Nada previsto nem registrado hoje.";
    }

    private static string? Tasks(PatientState state, DateTimeOffset dayStart, DateTimeOffset at)
    {
        var records = state.Records
            .Where(record => record.ScheduledTime is not null)
            .ToLookup(record => CareRecordResponse.TaskIdOf(
                record.PlanItemId!.Value, record.ScheduledDate!.Value, record.ScheduledTime));
        var doses = DayTasks.Doses(state.Items, dayStart, at, state.Patient.TimeZone).ToList();
        var done = doses.Count(dose => records[dose.TaskId].Any(
            record => record.Status is RecordStatus.Done or RecordStatus.Partial));
        var missing = doses.Count(dose => !records[dose.TaskId].Any());
        return doses.Count == 0
            ? null
            : $"Tarefas até as 20h: {done} feitas, {doses.Count - done - missing} não feitas, {missing} sem registro.";
    }

    private static string? Incidents(PatientState state, DateTimeOffset dayStart)
    {
        var count = state.Records.Count(record => record.Type == RecordType.Incident && record.At >= dayStart);
        return count == 0 ? null : $"Ocorrências: {count}.";
    }

    /// <summary>Os urgentes já foram avisados na hora; os demais, pedidos desde o resumo anterior, entram aqui.</summary>
    private static string? Supplies(PatientState state, DateTimeOffset at)
    {
        var count = state.NewSupplies.Count(item => item.ReceivedAt > at.AddDays(-1) && item.ReceivedAt <= at);
        return count == 0 ? null : $"Itens novos na Reposição: {count}.";
    }

    private static string? Vacancies(TimedFacts facts) => facts.Vacancies.Count == 0
        ? null
        : $"Horários vagos nos próximos 7 dias: {facts.Vacancies.Count}, o primeiro "
            + $"{ShiftRules.Label(facts.Vacancies[0], facts.State.Patient.TimeZone)}.";
}
