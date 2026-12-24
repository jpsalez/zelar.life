namespace Zelar.Api.Modules.Shifts;

/// <summary>Um turno que repete. Os turnos de cada dia são gravados até o horizonte.</summary>
public class ShiftSeries
{
    public Guid Id { get; init; } = Guid.CreateVersion7();
    public required Guid PatientId { get; init; }
    public required Guid CaregiverUserId { get; init; }
    public required DateOnly FirstDate { get; init; }

    /// <summary>Hora local, no fuso do paciente.</summary>
    public required TimeOnly StartTime { get; init; }
    public required int DurationMinutes { get; init; }
    public required Repeat Repeat { get; init; }
    public DateOnly? Until { get; set; }
    public string? Note { get; init; }
    public bool AgreementOnFile { get; init; }
    public required Guid CreatedByUserId { get; init; }
    public required DateTimeOffset CreatedAt { get; init; }

    /// <summary>Até onde os turnos já foram criados; o que ficou para trás não é recriado.</summary>
    public required DateOnly GeneratedThrough { get; set; }
    public uint Version { get; set; }

    public IEnumerable<DateOnly> DatesBetween(DateOnly from, DateOnly to)
    {
        var last = Until < to ? Until.Value : to;
        for (var date = from > FirstDate ? from : FirstDate; date <= last; date = date.AddDays(1))
        {
            if (Repeat.OccursOn(FirstDate, date))
            {
                yield return date;
            }
        }
    }

    /// <summary>A série passa a acabar na véspera de <paramref name="date"/>, se ia além.</summary>
    public void CutBefore(DateOnly date)
    {
        if (Until is null || Until >= date)
        {
            Until = date.AddDays(-1);
        }
    }
}
