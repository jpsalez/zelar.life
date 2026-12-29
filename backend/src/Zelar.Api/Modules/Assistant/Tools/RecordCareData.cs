using System.Text.Json;
using Zelar.Api.Common;
using Zelar.Api.Modules.Records;

namespace Zelar.Api.Modules.Assistant.Tools;

/// <summary>
/// O <c>data</c> do <c>record_care</c>: um objeto por tipo que tem campos, todos texto, vazio quando não informado.
/// A dose do remédio vem à parte, em <c>statedDose</c>.
/// </summary>
public static class RecordCareData
{
    public static readonly JsonElement Schema = ToolInput.Schema(Object(new()
    {
        ["meal"] = Object(new()
        {
            ["food"] = ToolInput.FreeText,
            ["accepted"] = OneOf("all", "threeQuarters", "half", "quarter"),
            ["fluidsMl"] = Number("Líquidos em ml."),
        }),
        ["bath"] = Object(new() { ["kind"] = OneOf("shower", "bed", "seat"), ["skin"] = ToolInput.FreeText }),
        ["vitals"] = Object(new()
        {
            ["systolic"] = Number("Pressão máxima em mmHg: 13 por 8 é 130."),
            ["diastolic"] = Number("Pressão mínima em mmHg: 13 por 8 é 80."),
            ["glucose"] = Number("Glicemia."),
            ["temperature"] = Number("Temperatura em °C."),
            ["saturation"] = Number("Saturação em %."),
            ["weight"] = Number("Peso em kg."),
        }),
        ["exercise"] = Object(new() { ["minutes"] = Number("Minutos."), ["reaction"] = ToolInput.FreeText }),
        ["sleep"] = Object(new() { ["hours"] = Number("Horas dormidas."), ["wakeUps"] = Number("Vezes que acordou.") }),
        ["incident"] = Object(new()
        {
            ["category"] = OneOf("fall", "unwell", "other"),
            ["description"] = ToolInput.FreeText,
            ["severity"] = OneOf("mild", "moderate", "severe"),
            ["actionTaken"] = ToolInput.FreeText,
        }),
        ["mood"] = Object(new() { ["mood"] = OneOf("cheerful", "normal", "down", "confused", "agitated") }),
    }));

    /// <summary>
    /// Nada é inventado: o que o tipo exige e não foi dito volta como pergunta. Num "não feito" ou "não observado"
    /// vale o valor neutro que as telas gravam.
    /// </summary>
    /// <param name="dose">A do remédio.</param>
    /// <param name="medicationName">Só no remédio fora do plano.</param>
    public static RecordData Read(
        ToolCall call, RecordType type, RecordStatus status, string dose, string? medicationName)
    {
        var data = call.Input.TryGetValue("data", out var value) ? value : throw RecordRules.Invalid();
        var taken = RecordMarks.IsTaken(status);
        string? Text(string group, string name) => Field(data, group, name);
        double? Amount(string group, string name) => Parse(Text(group, name));
        T Required<T>(T? said, string what, T otherwise)
            where T : struct =>
            said ?? (taken ? throw Missing(what) : otherwise);

        return type switch
        {
            RecordType.Medication => new MedicationRecordData(dose, medicationName),
            RecordType.Meal => new MealData(
                Text("meal", "food") ?? "",
                Required(
                    Choice<MealAcceptance>(Text("meal", "accepted")), "quanto da refeição aceitou",
                    MealAcceptance.All),
                (int)(Amount("meal", "fluidsMl") ?? 0)),
            RecordType.Bath => new BathData(
                Required(Choice<BathKind>(Text("bath", "kind")), "como foi o banho", BathKind.Shower),
                Text("bath", "skin")),
            RecordType.Vitals => Measured(
                new VitalsData(
                    Amount("vitals", "systolic"), Amount("vitals", "diastolic"), Amount("vitals", "glucose"),
                    Amount("vitals", "temperature"), Amount("vitals", "saturation"), Amount("vitals", "weight")),
                taken),
            RecordType.Exercise => new ExerciseData(
                (int?)Amount("exercise", "minutes"), Text("exercise", "reaction")),
            RecordType.Sleep => new SleepData(
                Required(Amount("sleep", "hours"), "quantas horas dormiu", 0),
                (int)Required(Amount("sleep", "wakeUps"), "quantas vezes acordou", 0)),
            RecordType.Incident => new IncidentData(
                Choice<IncidentCategory>(Text("incident", "category")) ?? throw Missing("o tipo da ocorrência"),
                Text("incident", "description") ?? throw Missing("o que aconteceu"),
                Choice<IncidentSeverity>(Text("incident", "severity")) ?? throw Missing("a gravidade"),
                Text("incident", "actionTaken")),
            RecordType.Mood => new MoodData(Choice<Mood>(Text("mood", "mood")) ?? throw Missing("o humor")),
            RecordType.Hygiene => new HygieneData(),
            RecordType.Hydration => new HydrationData(),
            RecordType.Repositioning => new RepositioningData(),
            RecordType.Diaper => new DiaperData(),
            RecordType.Walk => new WalkData(),
            _ => new OtherData(),
        };
    }

    /// <summary>O valor de uma lista fechada; nulo se vazio.</summary>
    public static T? Choice<T>(string? text)
        where T : struct, Enum
    {
        if (text is null)
        {
            return null;
        }

        return Enum.TryParse<T>(text, ignoreCase: true, out var value) && Enum.IsDefined(value)
            ? value
            : throw RecordRules.Invalid();
    }

    private static VitalsData Measured(VitalsData vitals, bool taken) =>
        taken && vitals == new VitalsData() ? throw Missing("o valor medido") : vitals;

    private static object Object(Dictionary<string, object> properties) => new
    {
        type = "object",
        properties,
        required = properties.Keys,
        additionalProperties = false,
    };

    private static object OneOf(params string[] values) =>
        new { type = "string", @enum = values.Prepend("") };

    private static object Number(string description) =>
        new { type = "string", description = $"{description} Só o número." };

    private static string? Field(JsonElement data, string group, string name) =>
        data.ValueKind == JsonValueKind.Object && data.TryGetProperty(group, out var fields)
        && fields.ValueKind == JsonValueKind.Object && fields.TryGetProperty(name, out var value)
        && value.ValueKind == JsonValueKind.String && value.GetString()!.Trim() is { Length: > 0 } text
            ? text
            : null;

    private static double? Parse(string? text)
    {
        if (text is null)
        {
            return null;
        }

        return PtNumber.Parse(text) is { } number and <= 10_000
            ? (double)number
            : throw RecordRules.Invalid("Confira os números.");
    }

    private static ApiError Missing(string what) => RecordRules.Invalid($"Pergunte à pessoa {what}.");
}
