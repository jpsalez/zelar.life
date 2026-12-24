using System.Text.Json;
using Zelar.Api.Common;
using Zelar.Api.Data;
using Zelar.Api.Modules.Records;

namespace Zelar.Api.Modules.Assistant.Tools;

public class RecordsTool(ZelarDbContext database, TimeProvider clock) : QueryTool(database, clock)
{
    // Um mês cheio passa disso: ficam os mais recentes, e o modelo pede um período menor.
    private const int MaxRecords = 150;

    private static readonly Dictionary<string, RecordType> Types = Enum.GetValues<RecordType>()
        .ToDictionary(type => JsonNamingPolicy.CamelCase.ConvertName(type.ToString()));

    public override string Name => "get_records";

    public override string Description =>
        "Registros de cuidado de um período de até 31 dias, com autor, hora, motivo e marcas.";

    public override IReadOnlyDictionary<string, JsonElement> Parameters { get; } =
        new Dictionary<string, JsonElement>
        {
            ["from"] = ToolInput.Date,
            ["to"] = ToolInput.Date,
            ["types"] = ToolInput.Schema(new
            {
                type = "array",
                description = "Os tipos procurados; vazio para todos.",
                items = new
                {
                    type = "string",
                    @enum = Types.Keys,
                },
            }),
        };

    protected override Source Source => new("Registros", "/tarefas");

    protected override async Task<object> QueryAsync(Query query, CancellationToken cancellationToken)
    {
        var (from, end) = query.Call.Period();
        var zone = query.Patient.TimeZone;
        var types = query.Call.Texts("types")
            // Pelo nome exato: o Enum.TryParse aceitaria números e listas, que não casam com registro algum.
            .Select(name => Types.TryGetValue(name, out var type) ? type : throw RecordRules.Invalid())
            .ToArray();
        var (records, total) = await RecordQueries.LatestAsync(
            Database, query.Patient.Id, PatientTime.ToInstant(from, TimeOnly.MinValue, zone),
            PatientTime.ToInstant(end, TimeOnly.MinValue, zone), types, MaxRecords, cancellationToken);
        var context = await RecordQueries.ContextAsync(Database, query.Call.UserId, records, cancellationToken);
        return new
        {
            records = records.Select(record =>
                RecordFacts.From(CareRecordResponse.From(record, context), record.Title)),
            omitted = total - records.Count,
        };
    }
}
