using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using Zelar.Api.Common;

namespace Zelar.Api.Modules.Records;

// Os tipos de frontend/src/api/records.ts, um por tipo de registro.
// A base não é abstrata para que a falta do "type" vire erro de validação, e não falha do servidor.

[JsonPolymorphic(TypeDiscriminatorPropertyName = "type")]
[JsonDerivedType(typeof(MedicationRecordData), "medication")]
[JsonDerivedType(typeof(MealData), "meal")]
[JsonDerivedType(typeof(BathData), "bath")]
[JsonDerivedType(typeof(VitalsData), "vitals")]
[JsonDerivedType(typeof(ExerciseData), "exercise")]
[JsonDerivedType(typeof(SleepData), "sleep")]
[JsonDerivedType(typeof(IncidentData), "incident")]
[JsonDerivedType(typeof(MoodData), "mood")]
[JsonDerivedType(typeof(HygieneData), "hygiene")]
[JsonDerivedType(typeof(HydrationData), "hydration")]
[JsonDerivedType(typeof(RepositioningData), "repositioning")]
[JsonDerivedType(typeof(DiaperData), "diaper")]
[JsonDerivedType(typeof(WalkData), "walk")]
[JsonDerivedType(typeof(OtherData), "other")]
public record RecordData
{
    private static readonly JsonSerializerOptions Options = new(ApiJson.Options)
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    /// <summary>O tipo e o texto guardado no jsonb.</summary>
    public static (RecordType Type, string Json) Read(RecordData data)
    {
        JsonNode json;
        try
        {
            json = JsonSerializer.SerializeToNode(data, Options)!;
        }
        // Um número grande demais chega como infinito, que o JSON não escreve.
        catch (ArgumentException)
        {
            throw RecordRules.Invalid();
        }

        var type = json["type"]?.GetValue<string>() ?? throw RecordRules.Invalid();
        return (Enum.Parse<RecordType>(type, ignoreCase: true), json.ToJsonString(Options));
    }
}

public record MedicationRecordData(string Dose) : RecordData;

public enum MealAcceptance
{
    All,
    [JsonStringEnumMemberName("threeQuarters")]
    ThreeQuarters,
    Half,
    Quarter,
}

public record MealData(string Food, MealAcceptance Accepted, int FluidsMl) : RecordData;

public enum BathKind
{
    Shower,
    Bed,
    Seat,
}

public record BathData(BathKind Kind, string? Skin = null) : RecordData;

public record VitalsData(
    double? Systolic = null, double? Diastolic = null, double? Glucose = null, double? Temperature = null,
    double? Saturation = null, double? Weight = null) : RecordData;

public record ExerciseData(int? Minutes = null, string? Reaction = null) : RecordData;

public record SleepData(double Hours, int WakeUps) : RecordData;

public enum IncidentCategory
{
    Fall,
    Unwell,
    Other,
}

public enum IncidentSeverity
{
    Mild,
    Moderate,
    Severe,
}

public record IncidentData(
    IncidentCategory Category, string Description, IncidentSeverity Severity, string? ActionTaken = null) : RecordData;

public enum Mood
{
    Cheerful,
    Normal,
    Down,
    Confused,
    Agitated,
}

public record MoodData(Mood Mood) : RecordData;

public record HygieneData : RecordData;

public record HydrationData : RecordData;

public record RepositioningData : RecordData;

public record DiaperData : RecordData;

public record WalkData : RecordData;

public record OtherData : RecordData;
