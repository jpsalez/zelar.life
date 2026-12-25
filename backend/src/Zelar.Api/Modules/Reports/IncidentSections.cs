using Microsoft.EntityFrameworkCore;
using Zelar.Api.Common;
using Zelar.Api.Modules.Emergency;
using Zelar.Api.Modules.Records;

namespace Zelar.Api.Modules.Reports;

/// <summary>O relatório de ocorrências, e as ocorrências que os outros tipos listam.</summary>
public static class IncidentSections
{
    public static ReportBlock Falls(ReportData data, SourceBook book) => Block(
        data, book, "falls", "Quedas", "Quedas", incident => incident.Category == IncidentCategory.Fall);

    public static ReportBlock Others(ReportData data, SourceBook book) => Block(
        data, book, "others", "Outros episódios", "Outros episódios",
        incident => incident.Category != IncidentCategory.Fall);

    /// <summary>A contagem e a lista, por data, das ocorrências escolhidas.</summary>
    public static ReportBlock Block(
        ReportData data, SourceBook book, string key, string title, string fact, Func<IncidentData, bool> chosen)
    {
        var incidents = data.Taken<IncidentData>().Where(entry => chosen(entry.Data)).ToArray();
        return new(key, title)
        {
            Facts = incidents.Length == 0
                ? []
                : [new(fact, $"{incidents.Length}", book.Cite(incidents.Select(entry => entry.Record)))],
            Items = Items(data, book, incidents),
        };
    }

    public static ReportItem[] Items(
        ReportData data, SourceBook book, IEnumerable<(CareRecord Record, IncidentData Data)> incidents) =>
    [
        .. incidents.Select(entry => new ReportItem(
            entry.Record.At,
            RecordText.Incident(entry.Data) + RecordText.CorrectedMark(entry.Record),
            data.Names[entry.Record.AuthorUserId], book.Cite(entry.Record))),
    ];

    public static async Task<ReportBlock> EmergenciesAsync(
        ReportData data, SourceBook book, CancellationToken cancellationToken)
    {
        var (start, end) = (data.Period.Range.Start, data.Period.Range.End);
        var emergencies = await data.Database.Emergencies.AsNoTracking()
            .Where(emergency => emergency.PatientId == data.Patient.Id && emergency.MergedIntoId == null
                && emergency.StartedAt >= start && emergency.StartedAt < end)
            .OrderBy(emergency => emergency.StartedAt).ThenBy(emergency => emergency.Id)
            .ToListAsync(cancellationToken);
        var items = emergencies.Select(emergency =>
        {
            var by = data.Names[emergency.TriggeredByUserId];
            var text = $"{emergency.Reason}. {Outcome(data, emergency)}";
            var sources = book.CiteEvent(new(emergency.Id, emergency.StartedAt, by, $"Emergência: {text}"));
            return new ReportItem(emergency.StartedAt, text, by, sources);
        }).ToArray();
        return new("emergencies", "Emergências")
        {
            Facts = items.Length == 0
                ? []
                : [new("Emergências", $"{items.Length}", [.. items.SelectMany(item => item.Sources)])],
            Items = items,
        };
    }

    private static string Outcome(ReportData data, Emergency.Emergency emergency)
    {
        if (emergency.ClosedAt is not { } closedAt)
        {
            return "Em aberto.";
        }

        var outcome = emergency.Outcome == EmergencyOutcome.Mistake ? "Foi engano" : "Resolvida";
        return $"{outcome}, encerrada por {data.Names[emergency.ClosedByUserId!.Value]} em "
            + $"{PatientTime.DayAndTime(closedAt, data.Period.TimeZone)}.";
    }
}
