using System.Globalization;

namespace Zelar.Api.Modules.Plan;

/// <summary>As frases do Histórico, iguais às de frontend/src/utils/planText.ts.</summary>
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
        var warning = routine.Vitals is null ? "" : ". Avisa a família se passar dos limites.";
        return $"{routine.Name}{when}{warning}";
    }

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
        EveryNDays everyNDays => $"a cada {everyNDays.Every} dias",
        _ => throw new ArgumentOutOfRangeException(nameof(days)),
    };

    private static string Hours(double hours) => $"{Number(hours)} {(hours == 1 ? "hora" : "horas")}";

    private static string Number(double number) => number.ToString(CultureInfo.InvariantCulture);
}
