using System.Text.Json;
using Zelar.Api.Data;
using Zelar.Api.Modules.Records;

namespace Zelar.Api.Modules.Assistant.Tools;

public class DayTasksTool(ZelarDbContext database, TimeProvider clock) : QueryTool(database, clock)
{
    private const int MaxExtras = 50;

    public override string Name => "get_day_tasks";

    public override string Description =>
        "Tarefas de um dia, com o estado e o registro de cada uma, e os registros avulsos do dia.";

    public override IReadOnlyDictionary<string, JsonElement> Parameters { get; } =
        new Dictionary<string, JsonElement> { ["date"] = ToolInput.Date };

    protected override Source Source => new("Tarefas", "/tarefas");

    protected override async Task<object> QueryAsync(Query query, CancellationToken cancellationToken)
    {
        var (day, patient) = (query.Call.Day("date"), query.Patient);
        var tasks = await RecordQueries.DayTasksAsync(
            Database, query.Call.UserId, patient.Id, day, query.Now, cancellationToken);
        var extras = await RecordQueries.ExtraRecordsAsync(
            Database, query.Call.UserId, patient.Id, day, cancellationToken);
        return new
        {
            tasks = tasks.Select(task => new
            {
                task.Id,
                task.Kind,
                task.RecordType,
                task.Title,
                task.Note,
                task.Time,
                task.WindowEnd,
                task.Status,
                task.Late,
                record = task.Record is null ? null : RecordFacts.From(task.Record),
                otherRecords = task.OtherRecords.Select(record => RecordFacts.From(record)),
                task.AsNeeded,
            }),
            extraRecords = extras.TakeLast(MaxExtras)
                .Select(extra => RecordFacts.From(extra.Record, extra.TaskTitle)),
            omitted = Math.Max(0, extras.Length - MaxExtras),
        };
    }
}
