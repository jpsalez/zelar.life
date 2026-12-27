using System.Text.Json.Serialization;

namespace Zelar.Api.Modules.Plan;

// Os tipos de frontend/src/api/plan.ts, como chegam na API e como ficam no jsonb.
// As bases das uniões não são abstratas para que a falta do "kind" vire erro de validação, e não falha do servidor.

[JsonPolymorphic(TypeDiscriminatorPropertyName = "kind")]
[JsonDerivedType(typeof(EveryDay), "every_day")]
[JsonDerivedType(typeof(Weekdays), "weekdays")]
[JsonDerivedType(typeof(EveryNDays), "every_n_days")]
[JsonDerivedType(typeof(Once), "once")]
public record Days;

public record EveryDay : Days;

/// <summary>0 é domingo.</summary>
public record Weekdays(int[] Days) : Days;

public record EveryNDays(int Every, DateOnly From) : Days;

/// <summary>Só em rotina: a tarefa de um dia só.</summary>
public record Once(DateOnly Date) : Days;

[JsonPolymorphic(TypeDiscriminatorPropertyName = "kind")]
[JsonDerivedType(typeof(FixedTimes), "fixed")]
[JsonDerivedType(typeof(Interval), "interval")]
[JsonDerivedType(typeof(AsNeeded), "as_needed")]
public record Schedule;

public record FixedTimes(string[] Times) : Schedule;

public record Interval(int EveryHours, string StartsAt) : Schedule;

public record AsNeeded(string Reason, double MinIntervalHours, int MaxPerDay) : Schedule;

[JsonPolymorphic(TypeDiscriminatorPropertyName = "kind")]
[JsonDerivedType(typeof(Continuous), "continuous")]
[JsonDerivedType(typeof(Period), "period")]
public record Duration;

public record Continuous : Duration;

public record Period(DateOnly Until) : Duration;

[JsonPolymorphic(TypeDiscriminatorPropertyName = "kind")]
[JsonDerivedType(typeof(FixedTime), "fixed")]
[JsonDerivedType(typeof(TimeWindow), "window")]
public record Timing;

public record FixedTime(string Time) : Timing;

public record TimeWindow(string From, string To) : Timing;

public enum MedicationForm
{
    Tablet,
    Capsule,
    Drops,
    Ml,
    Sachet,
    Patch,
    Ointment,
}

public enum MedicationRoute
{
    Oral,
    Topical,
    Inhaled,
    Sublingual,
    Injectable,
}

public enum Condition
{
    None,
    Fasting,
    BeforeMeal,
    AfterMeal,
}

public enum RoutineType
{
    Meal,
    Bath,
    Hygiene,
    Vitals,
    Exercise,
    Hydration,
    Repositioning,
    Diaper,
    Walk,
    Other,
}

public enum VitalKind
{
    Pressure,
    Glucose,
    Saturation,
    Temperature,
    Weight,
}

public record Limits(
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] double? Min = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] double? Max = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] double? Diastolic = null);

public record Vitals(VitalKind[] Measure, Dictionary<VitalKind, Limits> Critical);

public abstract record PlanData
{
    public abstract string Name { get; init; }
    public abstract int? LateToleranceMinutes { get; init; }
}

public record MedicationData(
    string Name, string Strength, MedicationForm Form, double Amount, MedicationRoute Route, Schedule Schedule,
    Days Days, Condition Condition, Duration Duration, int? LateToleranceMinutes = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? PrescribedBy = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Notes = null) : PlanData;

public record RoutineItemData(
    RoutineType Type, string Name, Timing Timing, Days Recurrence, int? LateToleranceMinutes = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Instructions = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] Vitals? Vitals = null) : PlanData;
