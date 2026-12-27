using System.Globalization;

namespace Zelar.Api.Modules.Plan;

/// <summary>
/// As frases do Histórico, como as de frontend/src/utils/planText.ts, mais os campos fora do padrão: sem eles uma
/// mudança não apareceria.
/// </summary>
public static class PlanText
{
    public static readonly string[] WeekdayNames =
        ["domingos", "segundas", "terças", "quartas", "quintas", "sextas", "sábados"];

    /// <summary>Como ROUTINE_TYPE_LABELS de frontend/src/utils/planText.ts.</summary>
    public static string TypeName(RoutineType type) => type switch
    {
        RoutineType.Meal => "Refeição",
        RoutineType.Bath => "Banho",
        RoutineType.Hygiene => "Higiene",
        RoutineType.Vitals => "Sinais vitais",
        RoutineType.Exercise => "Exercício",
        RoutineType.Hydration => "Água",
        RoutineType.Repositioning => "Posição",
        RoutineType.Diaper => "Fralda",
        RoutineType.Walk => "Caminhada",
        _ => "Outro",
    };

    public static string Title(PlanData data) =>
        data is MedicationData medication ? $"{medication.Name} {medication.Strength}".Trim() : data.Name;

    /// <summary>O que o título e a descrição não dizem um do outro: o remédio e a dose, ou o tipo da rotina.</summary>
    public static string Identity(PlanData data) => data switch
    {
        RoutineItemData routine => TypeName(routine.Type),
        _ => Title(data),
    };

    /// <summary>Como "Mudou Losartana 50 mg".</summary>
    public static string Heading(PlanItemKind kind, PlanItemVersion version)
    {
        var verb = version.Action switch
        {
            PlanAction.Created => "Adicionou",
            PlanAction.Changed => "Mudou",
            PlanAction.Suspended => "Suspendeu",
            PlanAction.Reactivated => "Reativou",
            PlanAction.Deleted => "Excluiu",
            _ => throw new ArgumentOutOfRangeException(nameof(version)),
        };
        return $"{verb} {Title(PlanQueries.Read(kind, version.Data))}";
    }

    /// <summary>O título da mudança e, se o item continua valendo, como ficou.</summary>
    public static string Change(PlanItemKind kind, PlanItemVersion version) =>
        version.Action is PlanAction.Suspended or PlanAction.Deleted
            ? Heading(kind, version)
            : $"{Heading(kind, version)}: {Describe(PlanQueries.Read(kind, version.Data))}";

    public static string Describe(PlanData data) => data switch
    {
        MedicationData medication => Describe(medication),
        RoutineItemData routine => Describe(routine),
        _ => throw new ArgumentOutOfRangeException(nameof(data)),
    };

    public static string JoinList(IReadOnlyList<string> items) =>
        items.Count < 2 ? string.Concat(items) : $"{string.Join(", ", items.SkipLast(1))} e {items[^1]}";

    private static string Describe(MedicationData medication)
    {
        string[] parts =
        [
            Dose(medication),
            medication.Schedule is AsNeeded ? "" : DaysText(medication.Days),
            medication.Condition switch
            {
                Condition.Fasting => "em jejum",
                Condition.BeforeMeal => "antes da refeição",
                Condition.AfterMeal => "após a refeição",
                _ => "",
            },
            medication.Route switch
            {
                MedicationRoute.Topical => "via tópica",
                MedicationRoute.Inhaled => "via inalatória",
                MedicationRoute.Sublingual => "via sublingual",
                MedicationRoute.Injectable => "via injetável",
                _ => "",
            },
            medication.Duration is Period period
                ? string.Create(CultureInfo.InvariantCulture, $"até {period.Until:dd/MM/yyyy}")
                : "",
            Tolerance(medication.LateToleranceMinutes, PlanRules.MedicationTolerance),
            medication.PrescribedBy is { } doctor ? $"receitado por {doctor}" : "",
            medication.Notes is { } notes ? $"observação: {notes}" : "",
        ];
        return string.Join(", ", parts.Where(part => part.Length > 0));
    }

    private static string Describe(RoutineItemData routine)
    {
        var days = DaysText(routine.Recurrence);
        var when = routine.Timing switch
        {
            FixedTime fixedTime => $" às {fixedTime.Time}, {days}",
            TimeWindow window => $", {days}, entre {window.From} e {window.To}",
            _ => throw new ArgumentOutOfRangeException(nameof(routine)),
        };
        var tolerance = Tolerance(routine.LateToleranceMinutes, PlanRules.RoutineTolerance);
        string[] sentences =
        [
            $"{routine.Name}{when}{(tolerance.Length > 0 ? $", {tolerance}" : "")}",
            routine.Instructions is { } instructions ? $"Instruções: {instructions.TrimEnd('.')}" : "",
            routine.Vitals is { } vitals ? $"{Measures(vitals)}. Avisa a família se passar dos limites." : "",
        ];
        return string.Join(". ", sentences.Where(sentence => sentence.Length > 0));
    }

    private static string Tolerance(int? minutes, int standard) =>
        minutes is null || minutes == standard ? "" : $"tolerância de {minutes} min";

    /// <summary>Como "Mede pressão (máx. 180 por 110) e peso".</summary>
    private static string Measures(Vitals vitals) => $"Mede {JoinList([.. vitals.Measure.Select(kind =>
    {
        var name = kind switch
        {
            VitalKind.Pressure => "pressão",
            VitalKind.Glucose => "glicose",
            VitalKind.Saturation => "saturação",
            VitalKind.Temperature => "temperatura",
            _ => "peso",
        };
        var limits = vitals.Critical.GetValueOrDefault(kind);
        string[] bounds =
        [
            limits?.Min is { } min ? $"mín. {Number(min)}" : "",
            limits?.Max is { } max
                ? $"máx. {Number(max)}{(limits.Diastolic is { } diastolic ? $" por {Number(diastolic)}" : "")}"
                : "",
        ];
        var text = string.Join(", ", bounds.Where(bound => bound.Length > 0));
        return text.Length > 0 ? $"{name} ({text})" : name;
    })])}";

    private static string Dose(MedicationData medication)
    {
        var (one, many) = medication.Form switch
        {
            MedicationForm.Tablet => ("comprimido", "comprimidos"),
            MedicationForm.Capsule => ("cápsula", "cápsulas"),
            MedicationForm.Drops => ("gota", "gotas"),
            MedicationForm.Ml => ("ml", "ml"),
            MedicationForm.Sachet => ("sachê", "sachês"),
            MedicationForm.Patch => ("adesivo", "adesivos"),
            MedicationForm.Ointment => ("aplicação", "aplicações"),
            _ => throw new ArgumentOutOfRangeException(nameof(medication)),
        };
        var quantity = $"{Number(medication.Amount)} {(medication.Amount > 1 ? many : one)}";
        return medication.Schedule switch
        {
            FixedTimes fixedTimes => $"{quantity} às {JoinList(fixedTimes.Times)}",
            Interval interval =>
                $"{quantity} a cada {Hours(interval.EveryHours)}, a partir das {interval.StartsAt}",
            AsNeeded asNeeded =>
                $"{quantity} se {char.ToLower(asNeeded.Reason[0])}{asNeeded.Reason[1..]}, no mínimo "
                + $"{Hours(asNeeded.MinIntervalHours)} entre doses, até {asNeeded.MaxPerDay} por dia",
            _ => throw new ArgumentOutOfRangeException(nameof(medication)),
        };
    }

    private static string DaysText(Days days) => days switch
    {
        EveryDay => "todos os dias",
        Weekdays weekdays => $"às {JoinList([.. weekdays.Days.Select(day => WeekdayNames[day])])}",
        EveryNDays everyNDays => string.Create(
            CultureInfo.InvariantCulture, $"a cada {everyNDays.Every} dias a partir de {everyNDays.From:dd/MM}"),
        Once once => string.Create(CultureInfo.InvariantCulture, $"só em {once.Date:dd/MM}"),
        _ => throw new ArgumentOutOfRangeException(nameof(days)),
    };

    private static string Hours(double hours) => $"{Number(hours)} {(hours == 1 ? "hora" : "horas")}";

    private static string Number(double number) => number.ToString(CultureInfo.InvariantCulture);
}
