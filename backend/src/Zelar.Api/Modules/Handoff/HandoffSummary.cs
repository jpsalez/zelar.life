using System.Globalization;
using System.Text.Json;
using Zelar.Api.Common;
using Zelar.Api.Modules.Records;

namespace Zelar.Api.Modules.Handoff;

/// <summary>Do que o resumo é feito.</summary>
/// <param name="Records">Os ativos com a hora do fato dentro do turno, em ordem.</param>
public record SummaryFacts(
    IReadOnlyCollection<CareRecord> Records, int DoneTasks, int PlannedTasks,
    IReadOnlyDictionary<string, VitalsRange> Ranges, string TimeZone);

/// <summary>
/// O resumo por regra, sem IA (contrato 8.1): só o que foi registrado, sem julgar. Cada linha começa pela hora e
/// pelo nome do registro de origem.
/// </summary>
public static class HandoffSummary
{
    /// <param name="added">Os gravados pelo próprio encerramento.</param>
    public static string Write(SummaryFacts facts, IEnumerable<CareRecord> added)
    {
        var (turnRecords, doneTasks, plannedTasks, ranges, timeZone) = facts;
        CareRecord[] records = [.. turnRecords, .. added];
        if (records.Length == 0)
        {
            return "";
        }

        var zone = TimeZoneInfo.FindSystemTimeZoneById(timeZone);
        var entries = records.Select(record => (
            Record: record, Data: JsonSerializer.Deserialize<RecordData>(record.Data, ApiJson.Options)!)).ToList();
        string Line(CareRecord record, string fallback, string text) => string.Create(
            CultureInfo.InvariantCulture,
            $"{TimeZoneInfo.ConvertTime(record.At, zone):HH:mm} {Name(record, fallback)}: {text}");

        IEnumerable<string> lines =
        [
            .. entries.Where(entry => entry.Data is IncidentData)
                .Select(entry => Line(entry.Record, "Ocorrência", Describe((IncidentData)entry.Data))),
            .. records.Where(record => record.Type == RecordType.Medication && record.Status != RecordStatus.Done)
                .Select(record => Line(record, "Remédio", StatusText(record, "não dado"))),
            .. records.Where(record => record.Status == RecordStatus.Done && record.Reason is not null)
                .Select(record => Line(record, "Registro", $"feito com atraso. Motivo: {record.Reason}")),
            .. records.Where(record => record.Flags.Contains(RecordFlag.PossibleDoubleDose))
                .Select(record => Line(record, "Remédio", "possível dose dupla")),
            .. records.Where(record => record.Flags.Contains(RecordFlag.OverLimit))
                .Select(record => Line(record, "Remédio", "acima do limite de doses")),
            .. entries.Where(entry => entry.Data is VitalsData)
                .Select(entry => (entry.Record, Text: OutOfRange((VitalsData)entry.Data, ranges)))
                .Where(entry => entry.Text.Length > 0)
                .Select(entry => Line(entry.Record, "Sinais vitais", $"fora da faixa: {entry.Text}")),
            .. plannedTasks > 0 ? [$"Tarefas feitas: {doneTasks} de {plannedTasks}."] : Array.Empty<string>(),
            .. entries.Where(entry => entry.Data is MealData)
                .Select(entry => Line(entry.Record, "Refeição", Describe(entry.Record, (MealData)entry.Data))),
        ];
        return string.Join('\n', lines);
    }

    private static string Name(CareRecord record, string fallback) =>
        record.Title.Length > 0 ? record.Title : fallback;

    private static string StatusText(CareRecord record, string notDone)
    {
        var status = record.Status switch
        {
            RecordStatus.Partial => "parcial",
            RecordStatus.NotObserved => "não observado",
            _ => notDone,
        };
        return $"{status}. Motivo: {record.Reason}";
    }

    public static string Describe(IncidentData incident)
    {
        var category = incident.Category switch
        {
            IncidentCategory.Fall => "queda",
            IncidentCategory.Unwell => "mal-estar",
            _ => "outra ocorrência",
        };
        var severity = incident.Severity switch
        {
            IncidentSeverity.Mild => "leve",
            IncidentSeverity.Moderate => "moderada",
            _ => "grave",
        };
        var action = incident.ActionTaken is null ? "" : $" Conduta: {incident.ActionTaken}";
        return $"{category} ({severity}). {incident.Description}{action}";
    }

    public static string Describe(CareRecord record, MealData meal)
    {
        if (record.Status is RecordStatus.NotDone or RecordStatus.NotObserved)
        {
            return StatusText(record, "não feito");
        }

        var accepted = meal.Accepted switch
        {
            MealAcceptance.All => "comeu tudo",
            MealAcceptance.ThreeQuarters => "comeu 3/4",
            MealAcceptance.Half => "comeu metade",
            _ => "comeu 1/4",
        };
        string[] parts = [meal.Food, accepted, meal.FluidsMl > 0 ? $"{meal.FluidsMl} ml" : ""];
        return string.Join(", ", parts.Where(part => part.Length > 0));
    }

    private static string OutOfRange(VitalsData vitals, IReadOnlyDictionary<string, VitalsRange> ranges)
    {
        (string Key, string Label, double? Value)[] measures =
        [
            ("systolic", "pressão sistólica", vitals.Systolic),
            ("diastolic", "pressão diastólica", vitals.Diastolic),
            ("glucose", "glicemia", vitals.Glucose),
            ("temperature", "temperatura", vitals.Temperature),
            ("saturation", "saturação", vitals.Saturation),
        ];
        return string.Join(", ", measures
            .Where(measure => measure.Value is { } value
                && (value < ranges[measure.Key].Normal[0] || value > ranges[measure.Key].Normal[1]))
            .Select(measure => string.Create(CultureInfo.InvariantCulture, $"{measure.Label} {measure.Value}")));
    }
}
