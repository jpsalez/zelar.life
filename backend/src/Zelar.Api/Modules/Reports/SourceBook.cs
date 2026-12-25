using Zelar.Api.Common;
using Zelar.Api.Modules.Plan;
using Zelar.Api.Modules.Records;

namespace Zelar.Api.Modules.Reports;

/// <summary>Junta as fontes que as seções citam e os dias que têm registro do tipo.</summary>
public class SourceBook(ReportData data)
{
    private readonly Dictionary<Guid, SourceRecord> _sources = [];
    private readonly HashSet<DateOnly> _days = [];

    public SourceRecord[] Sources => [.. _sources.Values.OrderBy(source => source.At).ThenBy(source => source.Id)];

    public IReadOnlySet<DateOnly> Days => _days;

    public Guid[] Cite(params IEnumerable<CareRecord> records) =>
    [
        .. records.Select(record =>
        {
            _days.Add(data.DayOf(record));
            return Add(new(record.Id, record.At, data.Names[record.AuthorUserId], RecordText.Describe(record)));
        }),
    ];

    /// <summary>A versão do plano, que não conta como dia com registro.</summary>
    public Guid Cite(PlanItem item, PlanItemVersion version) => Add(new(
        version.Id, version.EffectiveFrom, data.Names[version.AuthorUserId],
        $"Plano: {PlanText.Change(item.Kind, version)}"));

    /// <summary>Turno, passagem ou emergência.</summary>
    /// <param name="countedAt">O instante cujo dia conta, se não for o da fonte.</param>
    public Guid[] CiteEvent(SourceRecord source, DateTimeOffset? countedAt = null)
    {
        _days.Add(PatientTime.ToDate(countedAt ?? source.At, data.Period.TimeZone));
        return [Add(source)];
    }

    public Guid[] CiteCoverage() =>
        [Add(new(data.Patient.Id, data.Period.Range.Start, "Sistema", "Cobertura necessária do paciente"))];

    private Guid Add(SourceRecord source)
    {
        _sources[source.Id] = source;
        return source.Id;
    }
}
