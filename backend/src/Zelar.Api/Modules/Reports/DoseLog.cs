using Zelar.Api.Modules.Plan;
using Zelar.Api.Modules.Records;

namespace Zelar.Api.Modules.Reports;

/// <summary>Uma dose ou ocorrência com hora do período e o que foi registrado dela.</summary>
/// <param name="Records">O principal primeiro; vazio se nada foi registrado.</param>
public record LoggedDose(PlanItem Item, string Title, DateTimeOffset At, CareRecord[] Records)
{
    public RecordStatus? Status => DayTasks.StatusOf(Records);

    /// <summary>Os registros ou, sem eles, o plano que a previu.</summary>
    public Guid[] Cite(SourceBook book) => Records.Length > 0 ? book.Cite(Records) : [CitePlan(book)];

    public Guid CitePlan(SourceBook book) => book.Cite(Item, PlanRules.InForceOrFirst(Item.Versions, At));

    public static Guid[] CiteAll(IEnumerable<LoggedDose> doses, SourceBook book) =>
        [.. doses.SelectMany(dose => dose.Cite(book)).Distinct()];
}

public static class DoseLog
{
    /// <summary>
    /// As previstas pela mesma geração do dia e as registradas que saíram do plano. A que ainda está no prazo e não
    /// tem registro fica de fora.
    /// </summary>
    public static LoggedDose[] Of(ReportData data)
    {
        var (start, end) = (data.Period.Range.Start, data.Period.Range.End);
        var planned = DayTasks.Doses(data.Items, start, end.AddTicks(-1), data.Period.TimeZone)
            .ToDictionary(dose => dose.TaskId);
        var recorded = DayTasks.MainFirst(data.Records.Where(record => record.ScheduledTime is not null))
            .ToLookup(record => CareRecordResponse.TaskIdOf(
                record.PlanItemId!.Value, record.ScheduledDate!.Value, record.ScheduledTime));
        var items = data.Items.ToDictionary(item => item.Id);
        return
        [
            .. planned.Keys.Union(recorded.Select(group => group.Key))
                .Where(id => recorded.Contains(id) || planned[id].Deadline <= data.Now)
                .Select(id => Logged(id, [.. recorded[id]]))
                .OrderBy(dose => dose.At),
        ];

        LoggedDose Logged(string taskId, CareRecord[] records)
        {
            var (itemId, _, _) = RecordRules.ParseTaskId(taskId);
            var dose = planned.GetValueOrDefault(taskId);
            return new(
                items[itemId], records.FirstOrDefault()?.Title ?? dose!.Title, dose?.At ?? records[0].At, records);
        }
    }
}
