using System.Text.Json;
using Zelar.Api.Common;
using Zelar.Api.Modules.Handoff;
using Zelar.Api.Modules.Records;

namespace Zelar.Api.Modules.Reports;

/// <summary>Um registro em palavras, para os itens e para "De onde veio".</summary>
public static class RecordText
{
    public static RecordData Read(CareRecord record) =>
        JsonSerializer.Deserialize<RecordData>(record.Data, ApiJson.Options)!;

    public static string Status(RecordStatus? status) => status switch
    {
        RecordStatus.Done => "feita",
        RecordStatus.Partial => "em parte",
        RecordStatus.NotDone => "não feita",
        RecordStatus.NotObserved => "não observada",
        _ => "sem registro",
    };

    public static string Mood(Mood mood) => mood switch
    {
        Records.Mood.Cheerful => "Alegria",
        Records.Mood.Normal => "Humor habitual",
        Records.Mood.Down => "Desânimo",
        Records.Mood.Confused => "Confusão",
        _ => "Agitação",
    };

    public static string Incident(IncidentData incident) =>
        ReportFormat.Capitalized(HandoffSummary.Describe(incident));

    public static string CorrectedMark(CareRecord record) => record.Edits.Count > 0 ? " (corrigido)" : "";

    /// <summary>"Banho: não feita. Motivo: Recusou".</summary>
    public static string StatusAndReason(CareRecord record)
    {
        var name = record.Title.Length > 0 ? record.Title : TypeName(record.Type);
        var label = record.Status == RecordStatus.Done ? "Motivo do atraso" : "Motivo";
        var reason = record.Reason is null ? "" : $". {label}: {record.Reason}";
        return $"{name}: {Status(record.Status)}{reason}{CorrectedMark(record)}";
    }

    public static string Describe(CareRecord record)
    {
        string[] parts =
        [
            StatusAndReason(record),
            RecordMarks.IsTaken(record.Status) ? Content(record) : "",
            record.Note ?? "",
            record.OffShift ? "Fora do turno" : "",
            record.ByFamily ? "Registrado por familiar" : "",
        ];
        return string.Join(". ", parts.Where(part => part.Length > 0));
    }

    private static string Content(CareRecord record) => Read(record) switch
    {
        MealData meal => HandoffSummary.Describe(record, meal),
        IncidentData incident => Incident(incident),
        VitalsData vitals => Vitals(vitals),
        SleepData sleep => $"{ReportFormat.Number(sleep.Hours)} h de sono, despertares: {sleep.WakeUps}",
        MoodData mood => Mood(mood.Mood),
        MedicationRecordData medication => medication.Dose,
        _ => "",
    };

    private static string Vitals(VitalsData vitals) => string.Join(", ", VitalMeasures.All
        .Where(measure => measure.Read(vitals) is not null)
        .Select(measure => $"{measure.Label} {ReportFormat.Number(measure.Read(vitals)!.Value)}"));

    private static string TypeName(RecordType type) => type switch
    {
        RecordType.Medication => "Remédio",
        RecordType.Meal => "Refeição",
        RecordType.Bath => "Banho",
        RecordType.Vitals => "Sinais vitais",
        RecordType.Exercise => "Exercício",
        RecordType.Sleep => "Sono",
        RecordType.Incident => "Ocorrência",
        RecordType.Mood => "Humor",
        RecordType.Hydration => "Água",
        _ => "Cuidado",
    };
}

/// <param name="Key">O nome do campo no registro e em <see cref="VitalsRules"/>.</param>
public record VitalMeasure(string Key, string Label, Func<VitalsData, double?> Read);

public static class VitalMeasures
{
    public static readonly VitalMeasure[] All =
    [
        new("systolic", "Pressão sistólica", vitals => vitals.Systolic),
        new("diastolic", "Pressão diastólica", vitals => vitals.Diastolic),
        new("glucose", "Glicemia", vitals => vitals.Glucose),
        new("temperature", "Temperatura", vitals => vitals.Temperature),
        new("saturation", "Saturação", vitals => vitals.Saturation),
        new("weight", "Peso", vitals => vitals.Weight),
    ];
}
