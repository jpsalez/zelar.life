using System.Globalization;
using System.Text.Json;
using Zelar.Api.Common;
using Zelar.Api.Data;
using Zelar.Api.Modules.Assistant.Tools;
using Zelar.Api.Modules.Handoff;
using Zelar.Api.Modules.Plan;
using Zelar.Api.Modules.Records;
using Zelar.Api.Modules.Shopping;

namespace Zelar.Api.Modules.Assistant;

/// <summary>O que o app entendeu e gravou, montado do que está no banco.</summary>
public static class SavedCards
{
    public static async Task<Saved> OfAsync(
        ZelarDbContext database, AgentAction action, string timeZone, CancellationToken cancellationToken)
    {
        var zone = TimeZoneInfo.FindSystemTimeZoneById(timeZone);
        return action.EntityType switch
        {
            nameof(Account) =>
                Of((await database.Accounts.FindAsync([action.EntityId], cancellationToken))!, action.Tool, zone),
            nameof(ShoppingItem) =>
                Of((await database.ShoppingItems.FindAsync([action.EntityId], cancellationToken))!, action),
            nameof(PatientFact) => new(
                "fact", "Aprendi",
                (await database.PatientFacts.FindAsync([action.EntityId], cancellationToken))!.Text),
            nameof(PlanItem) => Of(
                await PlanQueries.ItemAsync(database, action.PatientId, action.EntityId, cancellationToken)),
            nameof(HandoffNote) => await AddHandoffNoteTool.CardAsync(database, action, cancellationToken),
            _ => Of((await database.CareRecords.FindAsync([action.EntityId], cancellationToken))!, zone),
        };
    }

    /// <summary>O item pedido de novo não é do assistente: a ação aponta para o que já estava na lista.</summary>
    private static Saved Of(ShoppingItem item, AgentAction action)
    {
        var done = action.Tool switch
        {
            ClaimSupplyTool.ToolName => "Você vai comprar",
            CompleteSupplyTool.ToolName => "Chegou",
            _ => item.Id == action.Id ? "Pedido na Reposição" : "Já estava na Reposição; juntei o que você disse",
        };
        return new("supply", item.Title, Join([done, item.Quantity, item.Notes, item.Urgent ? "urgente" : null]));
    }

    /// <summary>A tarefa de um dia só, como foi criada ou está.</summary>
    private static Saved Of(PlanItem item)
    {
        var data = (RoutineItemData)PlanQueries.Read(item.Kind, PlanRules.Latest(item.Versions).Data);
        var day = string.Create(
            CultureInfo.InvariantCulture,
            $"Tarefa para {((Once)data.Recurrence).Date:dd/MM} às {((FixedTime)data.Timing).Time}");
        return new("record", data.Name, Join([day, data.Instructions]));
    }

    private static Saved Of(CareRecord record, TimeZoneInfo zone)
    {
        var data = JsonSerializer.Deserialize<RecordData>(record.Data, ApiJson.Options)!;
        string?[] parts =
        [
            $"{StatusText(record.Status)} em {Local(record.At, zone)}",
            DoseTime(record),
            // Sem o fato, os valores são só os neutros.
            RecordMarks.IsTaken(record.Status) ? Describe(record, data) : null,
            record.Reason is null ? null
                : $"{(record.Status == RecordStatus.Done ? "motivo do atraso" : "motivo")}: {record.Reason}",
            record.Note,
            record.OffShift ? "fora do turno" : null,
            record.ByFamily ? "registrado por familiar" : null,
        ];
        return new(
            "record", record.Title is "" ? TypeText(record.Type) : record.Title, Join(parts),
            record.ByFamily ? "byFamily" : record.OffShift ? "offShift" : null);
    }

    /// <summary>Qual dose foi marcada, quando o registro sai em outro horário.</summary>
    private static string? DoseTime(CareRecord record) =>
        record is { Type: RecordType.Medication, ScheduledTime: { } time }
            ? string.Create(CultureInfo.InvariantCulture, $"dose das {time:HH:mm}")
            : null;

    /// <summary>O apagado não repete o texto.</summary>
    private static Saved Of(Account account, string tool, TimeZoneInfo zone)
    {
        var (title, what) = tool switch
        {
            UpdateAccountTool.ToolName => ("Relato corrigido", account.What),
            DeleteAccountTool.ToolName => ("Relato apagado", null),
            _ => ("Relato anotado", account.What),
        };
        string?[] parts =
        [
            what,
            Local(account.OccurredAt, zone),
            what is null || account.Involved is null ? null : $"envolvido: {account.Involved}",
            what is null ? null : "Só você e o responsável veem",
        ];
        return new("note", title, Join(parts));
    }

    private static string Join(IEnumerable<string?> parts) =>
        string.Join(" · ", parts.Where(part => !string.IsNullOrEmpty(part)));

    private static string Local(DateTimeOffset at, TimeZoneInfo zone) => PatientTime.DayAndTime(at, zone.Id);

    private static string? Describe(CareRecord record, RecordData data) => data switch
    {
        MedicationRecordData medication => medication.Dose,
        MealData meal => HandoffSummary.Describe(record, meal),
        IncidentData incident => HandoffSummary.Describe(incident),
        VitalsData vitals => Join(
        [
            Measure("pressão sistólica", vitals.Systolic), Measure("diastólica", vitals.Diastolic),
            Measure("glicemia", vitals.Glucose), Measure("temperatura", vitals.Temperature),
            Measure("saturação", vitals.Saturation), Measure("peso", vitals.Weight),
        ]),
        SleepData sleep => Join([Measure("horas de sono", sleep.Hours), Measure("acordou", sleep.WakeUps)]),
        ExerciseData exercise => Join([Measure("minutos", exercise.Minutes), exercise.Reaction]),
        BathData bath => Join([BathText(bath.Kind), bath.Skin]),
        MoodData mood => MoodText(mood.Mood),
        _ => null,
    };

    private static string? Measure(string label, double? value) =>
        value is null ? null : string.Create(CultureInfo.InvariantCulture, $"{label}: {value}");

    private static string StatusText(RecordStatus status) => status switch
    {
        RecordStatus.Done => "Feito",
        RecordStatus.Partial => "Parcial",
        RecordStatus.NotDone => "Não feito",
        _ => "Não observado",
    };

    private static string TypeText(RecordType type) => type switch
    {
        RecordType.Medication => "Remédio",
        RecordType.Meal => "Refeição",
        RecordType.Bath => "Banho",
        RecordType.Vitals => "Sinais vitais",
        RecordType.Exercise => "Exercício",
        RecordType.Sleep => "Sono",
        RecordType.Incident => "Ocorrência",
        RecordType.Mood => "Humor",
        RecordType.Hygiene => "Higiene",
        RecordType.Hydration => "Hidratação",
        RecordType.Repositioning => "Mudança de posição",
        RecordType.Diaper => "Troca de fralda",
        RecordType.Walk => "Caminhada",
        _ => "Registro",
    };

    private static string BathText(BathKind kind) => kind switch
    {
        BathKind.Bed => "no leito",
        BathKind.Seat => "de assento",
        _ => "de chuveiro",
    };

    private static string MoodText(Mood mood) => mood switch
    {
        Mood.Cheerful => "alegre",
        Mood.Down => "desanimado",
        Mood.Confused => "confuso",
        Mood.Agitated => "agitado",
        _ => "normal",
    };
}
