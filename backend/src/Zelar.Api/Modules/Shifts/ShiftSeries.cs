using Zelar.Api.Common;
using Zelar.Api.Modules.Patients;
using Zelar.Api.Modules.Records;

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

    /// <summary>
    /// O cuidador confirmou a série: os dias gerados depois nascem confirmados. Trocar o cuidador ou o horário cria
    /// outra série, que volta a pedir confirmação.
    /// </summary>
    public DateTimeOffset? ConfirmedAt { get; set; }

    /// <summary>Até onde os turnos já foram criados; o que ficou para trás não é recriado.</summary>
    public required DateOnly GeneratedThrough { get; set; }
    public uint Version { get; set; }

    public static ShiftSeries From(ShiftInput input, Patient patient, Guid actorId, DateTimeOffset now)
    {
        var zone = TimeZoneInfo.FindSystemTimeZoneById(patient.TimeZone);
        var start = TimeZoneInfo.ConvertTime(input.Start, zone).DateTime;
        var firstDate = DateOnly.FromDateTime(start);
        if (input.Until < firstDate)
        {
            throw RecordRules.Invalid("A repetição não pode terminar antes do primeiro dia.");
        }

        return new()
        {
            Id = ClientIds.OrNew(input.Id),
            PatientId = patient.Id,
            CaregiverUserId = input.CaregiverId,
            FirstDate = firstDate,
            StartTime = new TimeOnly(start.Hour, start.Minute),
            DurationMinutes = (int)(input.End - input.Start).TotalMinutes,
            Repeat = input.Repeat,
            Until = input.Until,
            Note = input.Note,
            AgreementOnFile = input.AgreementOnFile,
            CreatedByUserId = actorId,
            CreatedAt = now,
            GeneratedThrough = firstDate.AddDays(-1),
        };
    }

    public TimeRange PeriodOn(DateOnly date, string timeZoneId)
    {
        var start = PatientTime.ToInstant(date, StartTime, timeZoneId);
        return new(start, start.AddMinutes(DurationMinutes));
    }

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
