using System.Globalization;
using System.Text.Json;
using Zelar.Api.Common;
using Zelar.Api.Modules.Plan;
using Zelar.Api.Modules.Records;

namespace Zelar.Api.Modules.Assistant.Tools;

/// <summary>
/// Os campos de um item do plano escritos pelo modelo: todos texto, vazio para "não informado". Valem no
/// <c>fields</c> do <c>propose_plan_change</c>, onde o vazio de uma mudança fica como está, e na leitura da receita.
/// </summary>
public static class PlanFields
{
    private const string AllDays = "todos";
    public const string NoEnd = "contínuo";

    private static readonly Dictionary<string, object> Properties = new()
    {
        ["name"] = ToolInput.FreeText,
        ["strength"] = ToolInput.Described("A força do remédio, como 50 mg."),
        ["form"] = ToolInput.OneOf<MedicationForm>(optional: true),
        ["amount"] = ToolInput.Described("Quantidade por dose. Só o número."),
        ["route"] = ToolInput.OneOf<MedicationRoute>(optional: true),
        ["times"] = ToolInput.Described("Horários fixos, como 08:00, 20:00."),
        ["everyHours"] = ToolInput.Described("\"A cada X horas\": o X."),
        ["startsAt"] = ToolInput.Described("\"A cada X horas\": o primeiro horário."),
        ["asNeededReason"] = ToolInput.Described("\"Se necessário\": para que serve."),
        ["minIntervalHours"] = ToolInput.Described("\"Se necessário\": horas mínimas entre doses."),
        ["maxPerDay"] = ToolInput.Described("\"Se necessário\": máximo de doses por dia."),
        ["weekdays"] = ToolInput.Described($"Dias da semana, 0 é domingo, como 1,3,5; \"{AllDays}\" para todo dia."),
        ["everyNDays"] = ToolInput.Described("\"A cada N dias\": o N, contado de hoje."),
        ["condition"] = ToolInput.OneOf<Condition>(optional: true),
        ["until"] = ToolInput.Described($"Último dia, AAAA-MM-DD; \"{NoEnd}\" para sem fim."),
        ["lateToleranceMinutes"] = ToolInput.Described("Tolerância de atraso em minutos."),
        ["prescribedBy"] = ToolInput.FreeText,
        ["notes"] = ToolInput.FreeText,
        ["routineType"] = ToolInput.OneOf<RoutineType>(optional: true),
        ["time"] = ToolInput.Described("Rotina: hora marcada, HH:mm."),
        ["windowFrom"] = ToolInput.Described("Rotina em uma janela: começo."),
        ["windowTo"] = ToolInput.Described("Rotina em uma janela: fim."),
        ["instructions"] = ToolInput.Described("Rotina: como fazer."),
    };

    public static readonly JsonElement Schema = ToolInput.Schema(new
    {
        type = "object",
        properties = Properties,
        required = Properties.Keys,
        additionalProperties = false,
    });

    public static Dictionary<string, object> Only(params string[] names) =>
        names.ToDictionary(name => name, name => Properties[name]);

    /// <param name="current">O item em vigor; nulo na criação.</param>
    public static PlanData Read(ToolCall call, PlanItemKind kind, PlanData? current, DateOnly today)
    {
        var fields = call.Input.TryGetValue("fields", out var value) && value.ValueKind == JsonValueKind.Object
            ? value
            : throw RecordRules.Invalid();
        string? Text(string name) =>
            fields.TryGetProperty(name, out var field) && field.ValueKind == JsonValueKind.String
            && field.GetString()!.Trim() is { Length: > 0 } text
                ? text
                : null;
        return kind == PlanItemKind.Medication
            ? Medication(Text, current as MedicationData, today)
            : Routine(Text, current as RoutineItemData, today);
    }

    private static MedicationData Medication(Func<string, string?> text, MedicationData? current, DateOnly today)
    {
        var form = RecordCareData.Choice<MedicationForm>(text("form")) ?? current?.Form
            ?? throw RecordRules.Invalid("Pergunte à pessoa a forma do remédio (comprimido, gotas...).");
        var route = RecordCareData.Choice<MedicationRoute>(text("route")) ?? current?.Route
            ?? throw RecordRules.Invalid("Pergunte à pessoa a via do remédio (oral, injetável...).");
        return new(
            text("name") ?? current?.Name ?? "",
            text("strength") ?? current?.Strength ?? "",
            form,
            Number(text("amount")) ?? current?.Amount ?? 0,
            route,
            Times(text, current?.Schedule),
            Days(text, current?.Days, today),
            RecordCareData.Choice<Condition>(text("condition")) ?? current?.Condition ?? Condition.None,
            text("until") switch
            {
                null => current?.Duration ?? new Continuous(),
                NoEnd => new Continuous(),
                var until => new Period(RecordRules.ParseDate(until)),
            },
            Minutes(text) ?? current?.LateToleranceMinutes,
            text("prescribedBy") ?? current?.PrescribedBy,
            text("notes") ?? current?.Notes);
    }

    private static RoutineItemData Routine(Func<string, string?> text, RoutineItemData? current, DateOnly today)
    {
        var type = RecordCareData.Choice<RoutineType>(text("routineType")) ?? current?.Type
            ?? throw RecordRules.Invalid("Pergunte à pessoa o tipo da rotina.");
        if (current?.Type == RoutineType.Vitals && type != RoutineType.Vitals)
        {
            throw RecordRules.Invalid("Trocar o tipo de uma rotina de sinais vitais apaga os limites: só na tela.");
        }

        Timing timing = (text("time"), text("windowFrom"), text("windowTo")) switch
        {
            ({ } time, _, _) => new FixedTime(time),
            (_, { } from, { } to) => new TimeWindow(from, to),
            _ => current?.Timing ?? new Timing(),
        };
        return new(
            type, text("name") ?? current?.Name ?? "", timing, Days(text, current?.Recurrence, today),
            Minutes(text) ?? current?.LateToleranceMinutes, text("instructions") ?? current?.Instructions,
            current?.Vitals);
    }

    private static Schedule Times(Func<string, string?> text, Schedule? current)
    {
        bool Any(params string[] names) => names.Any(name => text(name) is not null);
        var asNeededInformed = Any("asNeededReason", "minIntervalHours", "maxPerDay");
        // Escolher um dos dois perderia o que a pessoa disse; no chat dá para perguntar.
        if (asNeededInformed && Any("times", "everyHours", "startsAt"))
        {
            throw RecordRules.Invalid(
                "O remédio é de horário certo ou \"se necessário\", não os dois. Pergunte à pessoa qual deles.");
        }

        if (text("times") is { } times)
        {
            return new FixedTimes(List(times));
        }

        if (Any("everyHours", "startsAt"))
        {
            var interval = current as Interval;
            return new Interval(
                Whole(text("everyHours")) ?? interval?.EveryHours ?? 0,
                text("startsAt") ?? interval?.StartsAt ?? "");
        }

        if (asNeededInformed)
        {
            var asNeeded = current as AsNeeded;
            return new AsNeeded(
                text("asNeededReason") ?? asNeeded?.Reason ?? "",
                Number(text("minIntervalHours")) ?? asNeeded?.MinIntervalHours ?? 0,
                Whole(text("maxPerDay")) ?? asNeeded?.MaxPerDay ?? 0);
        }

        return current ?? new Schedule();
    }

    public static Days Days(Func<string, string?> text, Days? current, DateOnly today) =>
        (text("weekdays"), text("everyNDays")) switch
        {
            (AllDays, _) => new EveryDay(),
            ({ } weekdays, _) => new Weekdays([.. List(weekdays).Select(day => Whole(day)!.Value)]),
            (_, { } every) => EveryN(Whole(every)!.Value, current, today),
            _ => current ?? new EveryDay(),
        };

    /// <summary>Repetir o mesmo N não muda o dia de que se conta.</summary>
    private static EveryNDays EveryN(int every, Days? current, DateOnly today) =>
        current is EveryNDays same && same.Every == every ? same : new(every, today);

    private static int? Minutes(Func<string, string?> text) => Whole(text("lateToleranceMinutes"));

    public static string[] List(string text) =>
        text.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

    /// <summary>Um número quebrado onde só cabe inteiro não é arredondado: seria chutar.</summary>
    public static int? Whole(string? text) => Number(text) switch
    {
        null => null,
        { } number when double.IsInteger(number) => (int)number,
        _ => throw RecordRules.Invalid("Confira os números."),
    };

    public static double? Number(string? text)
    {
        if (text is null)
        {
            return null;
        }

        return PtNumber.Parse(text) is { } number and <= 10_000
            ? double.Parse(number.ToString(CultureInfo.InvariantCulture), CultureInfo.InvariantCulture)
            : throw RecordRules.Invalid("Confira os números.");
    }
}
