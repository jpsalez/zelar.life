using System.Text.Json.Serialization;
using Zelar.Api.Common;

namespace Zelar.Api.Modules.Shifts;

/// <summary>Avisos de jornada, que não impedem salvar (contrato 5.9).</summary>
public enum ShiftWarning
{
    ShortRest,
    RotationWithoutAgreement,

    [JsonStringEnumMemberName("over_44h")]
    Over44Hours,
    Overlap,
}

public static class ShiftWarnings
{
    private static readonly TimeSpan MinRest = TimeSpan.FromHours(11);
    private static readonly TimeSpan MaxWeek = TimeSpan.FromHours(44);
    private static readonly RotationRepeat TwelveByThirtySix = new(12, 36);

    /// <param name="added">Os horários que a entrada criaria.</param>
    /// <param name="own">Os outros turnos previstos da pessoa, em todos os pacientes.</param>
    /// <param name="others">Os turnos das outras pessoas com o paciente.</param>
    public static ShiftWarning[] For(
        ShiftInput input, IReadOnlyList<TimeRange> added, IReadOnlyList<TimeRange> own,
        IReadOnlyList<TimeRange> others, string timeZoneId)
    {
        TimeRange[] all = [.. own, .. added];
        var found = new List<ShiftWarning>();
        if (LacksRest(added, all))
        {
            found.Add(ShiftWarning.ShortRest);
        }

        if (input.Repeat == TwelveByThirtySix && !input.AgreementOnFile)
        {
            found.Add(ShiftWarning.RotationWithoutAgreement);
        }

        if (ExceedsWeek(added, all, timeZoneId))
        {
            found.Add(ShiftWarning.Over44Hours);
        }

        if (added.Any(period => others.Any(period.Overlaps)))
        {
            found.Add(ShiftWarning.Overlap);
        }

        return [.. found];
    }

    /// <summary>Turnos encavalados dão intervalo negativo, que também é falta de descanso.</summary>
    private static bool LacksRest(IReadOnlyList<TimeRange> added, TimeRange[] all) =>
        added.Any(period => all.Any(other => !ReferenceEquals(period, other)
            && other.Start - period.End < MinRest && period.Start - other.End < MinRest));

    /// <summary>Semana de segunda a domingo; o turno inteiro conta no dia em que começou (contrato 5.4).</summary>
    private static bool ExceedsWeek(IReadOnlyList<TimeRange> added, TimeRange[] all, string timeZoneId)
    {
        DateOnly Monday(TimeRange period)
        {
            var date = PatientTime.ToDate(period.Start, timeZoneId);
            return date.AddDays(-(((int)date.DayOfWeek + 6) % 7));
        }

        var weeks = added.Select(Monday).ToHashSet();
        return all.GroupBy(Monday).Any(week => weeks.Contains(week.Key)
            // Turnos simultâneos, em dois pacientes, são as mesmas horas.
            && Coverage.Merge(week).Sum(period => (period.End - period.Start).Ticks) > MaxWeek.Ticks);
    }
}
