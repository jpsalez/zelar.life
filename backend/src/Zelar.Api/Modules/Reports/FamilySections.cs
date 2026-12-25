using Zelar.Api.Modules.Records;

namespace Zelar.Api.Modules.Reports;

/// <summary>O relatório para a família. Os relatos marcados entram depois, por quem gera.</summary>
public static class FamilySections
{
    public const string SensitiveKey = "sensitive";

    public static ReportBlock Mood(ReportData data, SourceBook book) => new("mood", "Humor")
    {
        Facts =
        [
            .. data.Taken<MoodData>()
                .GroupBy(entry => entry.Data.Mood)
                .OrderBy(group => group.Key)
                .Select(group => Days(data, book, group.Key, [.. group.Select(entry => entry.Record)])),
        ],
    };

    private static ReportFact Days(ReportData data, SourceBook book, Mood mood, CareRecord[] records)
    {
        var days = records.Select(data.DayOf).Distinct().Count();
        return new(RecordText.Mood(mood), days == 1 ? "1 dia" : $"{days} dias", book.Cite(records));
    }

    /// <summary>O comportamento é o que foi anotado junto do humor.</summary>
    public static ReportBlock Behavior(ReportData data, SourceBook book) => new("behavior", "Comportamento")
    {
        Items =
        [
            .. data.Taken<MoodData>()
                .Where(entry => !string.IsNullOrWhiteSpace(entry.Record.Note))
                .Select(entry => new ReportItem(
                    entry.Record.At,
                    $"{RecordText.Mood(entry.Data.Mood)}: {entry.Record.Note}"
                        + RecordText.CorrectedMark(entry.Record),
                    data.Names[entry.Record.AuthorUserId], book.Cite(entry.Record))),
        ],
    };

    public static ReportBlock Routine(ReportData data, SourceBook book)
    {
        var skipped = data.OncePerTask()
            .Where(record => record.Type is RecordType.Meal or RecordType.Bath or RecordType.Exercise
                or RecordType.Sleep or RecordType.Hydration && !RecordMarks.IsTaken(record.Status))
            .ToArray();
        return new("routine", "Rotina")
        {
            Facts = [.. Meals(data, book), .. Sleep(data, book), .. Counts(data, book)],
            Items =
            [
                .. skipped.Select(record => new ReportItem(
                    record.At, RecordText.StatusAndReason(record), data.Names[record.AuthorUserId], book.Cite(record))),
            ],
        };
    }

    private static IEnumerable<ReportFact> Meals(ReportData data, SourceBook book)
    {
        var meals = data.Taken<MealData>().ToArray();
        (MealAcceptance Accepted, string Label)[] amounts =
        [
            (MealAcceptance.All, "tudo"), (MealAcceptance.ThreeQuarters, "3/4"),
            (MealAcceptance.Half, "metade"), (MealAcceptance.Quarter, "1/4"),
        ];
        foreach (var (accepted, label) in amounts)
        {
            var matching = meals.Where(meal => meal.Data.Accepted == accepted).Select(meal => meal.Record).ToArray();
            if (matching.Length > 0)
            {
                yield return new($"Refeições em que comeu {label}", $"{matching.Length}", book.Cite(matching));
            }
        }

        var drinks = meals.Where(meal => meal.Data.FluidsMl > 0).ToArray();
        if (drinks.Length == 0)
        {
            yield break;
        }

        var total = drinks.Sum(meal => (long)meal.Data.FluidsMl);
        var days = drinks.Select(meal => data.DayOf(meal.Record)).Distinct().Count();
        var sources = book.Cite(drinks.Select(meal => meal.Record));
        yield return new("Líquidos nas refeições", $"{total} ml", sources);
        yield return new("Líquidos por dia com registro", $"{ReportFormat.Number((double)total / days)} ml", sources);
    }

    private static IEnumerable<ReportFact> Sleep(ReportData data, SourceBook book)
    {
        var nights = data.Taken<SleepData>().ToArray();
        if (nights.Length == 0)
        {
            yield break;
        }

        var sources = book.Cite(nights.Select(night => night.Record));
        yield return new(
            "Sono: média de horas", ReportFormat.Number(nights.Average(night => night.Data.Hours)), sources);
        yield return new(
            "Sono: média de despertares", ReportFormat.Number(nights.Average(night => night.Data.WakeUps)), sources);
    }

    private static IEnumerable<ReportFact> Counts(ReportData data, SourceBook book)
    {
        (RecordType Type, string Label)[] types =
            [(RecordType.Hydration, "Registros de água"), (RecordType.Bath, "Banhos"),
                (RecordType.Exercise, "Exercícios")];
        foreach (var (type, label) in types)
        {
            var records = data.OncePerTask()
                .Where(record => record.Type == type && RecordMarks.IsTaken(record.Status))
                .ToArray();
            if (records.Length > 0)
            {
                yield return new(label, $"{records.Length}", book.Cite(records));
            }
        }
    }

    public static ReportBlock Incidents(ReportData data, SourceBook book)
    {
        var incidents = data.Taken<IncidentData>().ToArray();
        (IncidentSeverity Severity, string Label)[] severities =
        [
            (IncidentSeverity.Mild, "leves"), (IncidentSeverity.Moderate, "moderadas"),
            (IncidentSeverity.Severe, "graves"),
        ];
        return new("incidents", "Ocorrências")
        {
            Facts =
            [
                .. from severity in severities
                   let matching = incidents.Where(entry => entry.Data.Severity == severity.Severity)
                       .Select(entry => entry.Record).ToArray()
                   where matching.Length > 0
                   select new ReportFact($"Ocorrências {severity.Label}", $"{matching.Length}", book.Cite(matching)),
            ],
            Items = IncidentSections.Items(data, book, incidents),
        };
    }
}
