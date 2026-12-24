using System.Text.Json.Serialization;

namespace Zelar.Api.Modules.Shifts;

/// <summary>A repetição de um turno, com as formas do tipo do front.</summary>
/// <remarks>A base não é abstrata para que a falta do "kind" vire erro de validação, e não falha do servidor.</remarks>
[JsonPolymorphic(TypeDiscriminatorPropertyName = "kind")]
[JsonDerivedType(typeof(NoRepeat), "none")]
[JsonDerivedType(typeof(DailyRepeat), "daily")]
[JsonDerivedType(typeof(WeekdaysRepeat), "weekdays")]
[JsonDerivedType(typeof(RotationRepeat), "rotation")]
[JsonDerivedType(typeof(EveryNDaysRepeat), "every_n_days")]
public record Repeat
{
    [JsonIgnore]
    public virtual bool IsValid => false;

    /// <param name="date">Nunca antes de <paramref name="first"/>.</param>
    public virtual bool OccursOn(DateOnly first, DateOnly date) => false;
}

public sealed record NoRepeat : Repeat
{
    public override bool IsValid => true;

    public override bool OccursOn(DateOnly first, DateOnly date) => date == first;
}

public sealed record DailyRepeat : Repeat
{
    public override bool IsValid => true;

    public override bool OccursOn(DateOnly first, DateOnly date) => true;
}

/// <summary>Dias da semana, com 0 = domingo.</summary>
public sealed record WeekdaysRepeat(int[] Days) : Repeat
{
    public override bool IsValid => Days.Length is > 0 and <= 7 && Days.All(day => day is >= 0 and <= 6);

    public override bool OccursOn(DateOnly first, DateOnly date) => Days.Contains((int)date.DayOfWeek);
}

/// <summary>Plantão e folga, como 12x36; o ciclo precisa fechar em dias inteiros.</summary>
public sealed record RotationRepeat(int HoursOn, int HoursOff) : Repeat
{
    private const int MaxCycleHours = 31 * 24;

    public override bool IsValid =>
        HoursOn is > 0 and <= MaxCycleHours && HoursOff is >= 0 and <= MaxCycleHours && (HoursOn + HoursOff) % 24 == 0;

    public override bool OccursOn(DateOnly first, DateOnly date) =>
        (date.DayNumber - first.DayNumber) % ((HoursOn + HoursOff) / 24) == 0;
}

public sealed record EveryNDaysRepeat(int Every) : Repeat
{
    public override bool IsValid => Every is >= 1 and <= 365;

    public override bool OccursOn(DateOnly first, DateOnly date) => (date.DayNumber - first.DayNumber) % Every == 0;
}
