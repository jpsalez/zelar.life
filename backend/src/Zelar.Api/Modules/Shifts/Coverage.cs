using Zelar.Api.Common;
using Zelar.Api.Modules.Patients;

namespace Zelar.Api.Modules.Shifts;

/// <summary>Os horários vagos: a cobertura necessária menos os turnos, por dia no fuso do paciente.</summary>
public static class Coverage
{
    /// <summary>Até onde se procuram vagos a avisar; o job e a Caixa precisam enxergar o mesmo.</summary>
    public const int UpcomingDays = 8;

    /// <summary>
    /// Sem nenhuma janela, a cobertura é o dia todo (contrato 14.1); com "sem cuidador fixo", nenhuma.
    /// </summary>
    public static List<TimeRange> Gaps(
        Patient patient, IReadOnlyCollection<CoverageWindow> windows, IReadOnlyCollection<TimeRange> taken,
        DateOnly from, DateOnly to)
    {
        var gaps = new List<TimeRange>();
        for (var day = from; day < to && !patient.NoCoverage; day = day.AddDays(1))
        {
            foreach (var required in Merge(RequiredOn(day, windows, patient.TimeZone)))
            {
                gaps.AddRange(Subtract(required, taken));
            }
        }

        return gaps;
    }

    /// <summary>
    /// Os vagos que ainda vão começar, em blocos que cabem num turno. O vago mais longo é cortado nas meias-noites,
    /// para os inícios não mudarem de um dia para o outro.
    /// </summary>
    /// <param name="gaps">Os de hoje até <see cref="UpcomingDays"/> dias à frente.</param>
    public static TimeRange[] Upcoming(IEnumerable<TimeRange> gaps, DateTimeOffset now, string timeZoneId) =>
        [.. Merge(gaps).SelectMany(gap => Blocks(gap, timeZoneId)).Where(block => block.Start > now)];

    private static IEnumerable<TimeRange> Blocks(TimeRange gap, string timeZoneId)
    {
        if (gap.End - gap.Start <= ScheduleRules.MaxDuration)
        {
            yield return gap;
            yield break;
        }

        for (var start = gap.Start; start < gap.End;)
        {
            var nextDay = PatientTime.ToDate(start, timeZoneId).AddDays(1);
            var midnight = PatientTime.ToInstant(nextDay, TimeOnly.MinValue, timeZoneId);
            var end = midnight < gap.End ? midnight : gap.End;
            // O dia em que o horário de verão acaba tem 25 h.
            var limit = start + ScheduleRules.MaxDuration;
            yield return new(start, end < limit ? end : limit);
            start = end;
        }
    }

    /// <summary>Junta os intervalos que se sobrepõem ou se encostam.</summary>
    public static List<TimeRange> Merge(IEnumerable<TimeRange> ranges)
    {
        var merged = new List<TimeRange>();
        foreach (var range in ranges.OrderBy(range => range.Start))
        {
            if (merged.Count > 0 && range.Start <= merged[^1].End)
            {
                merged[^1] = merged[^1] with { End = range.End > merged[^1].End ? range.End : merged[^1].End };
                continue;
            }

            merged.Add(range);
        }

        return merged;
    }

    /// <summary>Inclui o que sobra da janela da véspera que atravessa a meia-noite.</summary>
    private static IEnumerable<TimeRange> RequiredOn(
        DateOnly day, IReadOnlyCollection<CoverageWindow> windows, string timeZoneId)
    {
        var whole = new TimeRange(
            PatientTime.ToInstant(day, TimeOnly.MinValue, timeZoneId),
            PatientTime.ToInstant(day.AddDays(1), TimeOnly.MinValue, timeZoneId));
        if (windows.Count == 0)
        {
            return [whole];
        }

        return
            from date in new[] { day.AddDays(-1), day }
            from window in windows
            where window.Days.Contains((int)date.DayOfWeek)
            let start = PatientTime.ToInstant(date, window.From, timeZoneId)
            let end = PatientTime.ToInstant(
                window.To <= window.From ? date.AddDays(1) : date, window.To, timeZoneId)
            where start < whole.End && end > whole.Start
            select new TimeRange(start > whole.Start ? start : whole.Start, end < whole.End ? end : whole.End);
    }

    private static IEnumerable<TimeRange> Subtract(TimeRange required, IEnumerable<TimeRange> taken)
    {
        var free = required.Start;
        foreach (var range in taken.Where(required.Overlaps).OrderBy(range => range.Start))
        {
            if (range.Start > free)
            {
                yield return new(free, range.Start);
            }

            free = range.End > free ? range.End : free;
        }

        if (free < required.End)
        {
            yield return new(free, required.End);
        }
    }
}
