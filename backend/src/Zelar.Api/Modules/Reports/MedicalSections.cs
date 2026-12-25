using Zelar.Api.Modules.Plan;
using Zelar.Api.Modules.Records;

namespace Zelar.Api.Modules.Reports;

/// <summary>O relatório para o médico.</summary>
public static class MedicalSections
{
    public static ReportBlock Medication(ReportData data, SourceBook book)
    {
        var doses = DoseLog.Of(data).Where(dose => dose.Item.Kind == PlanItemKind.Medication).ToArray();
        var changes = Changes(data, book);
        var outsidePlan = data.Records
            .Where(record => record.Type == RecordType.Medication && record.PlanItemId is null)
            .ToArray();
        ReportFact[] facts =
        [
            .. doses.GroupBy(dose => dose.Item.Id).SelectMany(group => Adherence([.. group], book)),
            .. AsNeededUses(data, book),
            .. changes.Length == 0 ? [] : new[]
            {
                new ReportFact("Mudanças no período", $"{changes.Length}", [.. changes.SelectMany(c => c.Sources)]),
            },
            .. outsidePlan.Length == 0 ? [] : new[]
            {
                new ReportFact("Remédios fora do plano", $"{outsidePlan.Length}", book.Cite(outsidePlan)),
            },
        ];
        return new("medication", "Medicação")
        {
            Facts = facts,
            Items = [.. UnfinishedDoses.Items(data, doses, book), .. changes],
        };
    }

    /// <summary>Uma linha por situação; a adesão é feitas sobre previstas (contrato 9.3).</summary>
    private static IEnumerable<ReportFact> Adherence(LoggedDose[] doses, SourceBook book)
    {
        var title = doses[^1].Title;
        foreach (var (label, _, counts) in TaskSituations.All)
        {
            var counted = doses.Where(dose => counts(dose.Status)).ToArray();
            // Sem nenhuma na situação, o zero se apoia no plano que previu as doses.
            Guid[] sources = counted.Length > 0
                ? LoggedDose.CiteAll(counted, book)
                : [.. doses.Select(dose => dose.CitePlan(book)).Distinct()];
            yield return new($"{title}: {label}", $"{counted.Length}", sources);
        }

        var done = doses.Count(dose => dose.Status == RecordStatus.Done);
        yield return new(
            $"{title}: adesão", $"{Percent(done, doses.Length)}% ({done} de {doses.Length})",
            LoggedDose.CiteAll(doses, book));
    }

    /// <summary>100% e 0% só quando é tudo ou nada: o arredondamento não os inventa.</summary>
    public static int Percent(int done, int total)
    {
        var rounded = (int)Math.Round(100.0 * done / total, MidpointRounding.AwayFromZero);
        return Math.Clamp(rounded, done > 0 ? 1 : 0, done < total ? 99 : 100);
    }

    private static IEnumerable<ReportFact> AsNeededUses(ReportData data, SourceBook book) => data.Records
        .Where(record => record is { Type: RecordType.Medication, PlanItemId: not null, ScheduledTime: null }
            && RecordMarks.IsTaken(record.Status))
        .GroupBy(record => record.PlanItemId)
        .Select(uses => new ReportFact(
            $"{uses.Last().Title}: usos se necessário", $"{uses.Count()}", book.Cite(uses)));

    /// <summary>As mudanças de remédio que começaram a valer no período.</summary>
    private static ReportItem[] Changes(ReportData data, SourceBook book) =>
    [
        .. from item in data.Items
           where item.Kind == PlanItemKind.Medication
           from version in item.Versions
           where data.Period.Contains(version.EffectiveFrom) && version.EffectiveFrom <= data.Now
               && (version.SupersededAt is null || version.SupersededAt > version.EffectiveFrom)
           orderby version.EffectiveFrom, version.PlanVersion
           select new ReportItem(
               version.EffectiveFrom, PlanText.Change(item.Kind, version), data.Names[version.AuthorUserId],
               [book.Cite(item, version)]),
    ];

    public static ReportBlock Vitals(ReportData data, SourceBook book)
    {
        // A faixa normal é fixa; o plano só muda a crítica, que o relatório não usa.
        var ranges = VitalsRules.Ranges(data.Items, data.Now);
        // Duas medidas da mesma tarefa são duas medidas.
        var records = data.Taken<VitalsData>(data.Records).ToArray();
        var facts = new List<ReportFact>();
        var charts = new List<ReportChart>();
        foreach (var measure in VitalMeasures.All)
        {
            var normal = ranges.GetValueOrDefault(measure.Key)?.Normal;
            var points = records
                .Where(entry => measure.Read(entry.Data) is not null)
                .Select(entry => Point(entry.Record, measure.Read(entry.Data)!.Value))
                .ToArray();
            if (points.Length == 0)
            {
                continue;
            }

            charts.Add(new(measure.Key, measure.Label, normal, points));
            facts.AddRange(Statistics(measure.Label, normal, points));

            ChartPoint Point(CareRecord record, double value) => new(
                record.At, value, normal is not null && (value < normal[0] || value > normal[1]), book.Cite(record));
        }

        return new("vitals", "Sinais vitais") { Facts = [.. facts], Charts = [.. charts] };
    }

    private static IEnumerable<ReportFact> Statistics(string label, double[]? normal, ChartPoint[] points)
    {
        Guid[] all = [.. points.SelectMany(point => point.Sources)];
        ChartPoint lowest = points.MinBy(point => point.Value)!, highest = points.MaxBy(point => point.Value)!;
        yield return new($"{label}: medidas", $"{points.Length}", all);
        yield return new($"{label}: mínimo", ReportFormat.Number(lowest.Value), lowest.Sources);
        yield return new($"{label}: máximo", ReportFormat.Number(highest.Value), highest.Sources);
        yield return new($"{label}: média", ReportFormat.Number(points.Average(point => point.Value)), all);
        if (normal is null)
        {
            yield break;
        }

        var outside = points.Where(point => point.OutOfRange).ToArray();
        yield return new(
            $"{label}: fora da faixa", $"{outside.Length}",
            outside.Length > 0 ? [.. outside.SelectMany(point => point.Sources)] : all);
    }

    public static ReportBlock Symptoms(ReportData data, SourceBook book) => IncidentSections.Block(
        data, book, "symptoms", "Sintomas", "Episódios de mal-estar",
        incident => incident.Category == IncidentCategory.Unwell);
}
