using System.Text.RegularExpressions;
using Zelar.Api.Common;
using Zelar.Api.Modules.Patients;

namespace Zelar.Api.Modules.Plan;

public static partial class PlanRules
{
    public const int MedicationTolerance = 60;
    public const int RoutineTolerance = 30;
    private const int MaxTolerance = 24 * 60;
    // Sem teto, a conta de datas das tarefas estoura.
    private const int MaxMinIntervalHours = 7 * 24;

    /// <summary>A versão que vale num instante; nula antes da primeira vigência.</summary>
    public static PlanItemVersion? InForce(IEnumerable<PlanItemVersion> versions, DateTimeOffset at) =>
        versions.Where(version => version.SupersededAt is null && version.EffectiveFrom <= at)
            .MaxBy(version => (version.EffectiveFrom, version.PlanVersion));

    /// <summary>Antes de o item começar, vale a primeira versão dele.</summary>
    public static PlanItemVersion InForceOrFirst(IReadOnlyCollection<PlanItemVersion> versions, DateTimeOffset at) =>
        InForce(versions, at)
        ?? versions.Where(version => version.SupersededAt is null).MinBy(version => version.EffectiveFrom)!;

    public static DateOnly? OnceDate(PlanData data) =>
        data is RoutineItemData { Recurrence: Once once } ? once.Date : null;

    /// <summary>A data da tarefa de um dia só; nula no que se repete. Um item nunca muda de um para o outro.</summary>
    public static DateOnly? OnceDate(PlanItem item) =>
        OnceDate(PlanQueries.Read(item.Kind, Latest(item.Versions).Data));

    public static PlanItemVersion Latest(IEnumerable<PlanItemVersion> versions) =>
        versions.Where(version => version.SupersededAt is null)
            .MaxBy(version => (version.EffectiveFrom, version.PlanVersion))!;

    /// <summary>A próxima mudança agendada.</summary>
    public static PlanItemVersion? Upcoming(IEnumerable<PlanItemVersion> versions, DateTimeOffset now) =>
        versions.Where(version => version.SupersededAt is null && version.EffectiveFrom > now)
            .MinBy(version => (version.EffectiveFrom, version.PlanVersion));

    /// <summary>Apara os textos, ordena horários e dias, preenche a tolerância e descarta o que não se aplica.</summary>
    public static PlanData Normalize(PlanData data) => data switch
    {
        MedicationData medication => medication with
        {
            Name = medication.Name.Trim(),
            Strength = medication.Strength.Trim(),
            Schedule = medication.Schedule switch
            {
                FixedTimes fixedTimes => new FixedTimes([.. fixedTimes.Times.Order(StringComparer.Ordinal)]),
                AsNeeded asNeeded => asNeeded with { Reason = asNeeded.Reason.Trim() },
                var other => other,
            },
            Days = medication.Schedule is AsNeeded ? new EveryDay() : Normalize(medication.Days),
            LateToleranceMinutes = medication.LateToleranceMinutes ?? MedicationTolerance,
            PrescribedBy = Optional(medication.PrescribedBy),
            Notes = Optional(medication.Notes),
        },
        RoutineItemData routine => routine with
        {
            Name = routine.Name.Trim(),
            Recurrence = Normalize(routine.Recurrence),
            LateToleranceMinutes = routine.LateToleranceMinutes ?? RoutineTolerance,
            Instructions = Optional(routine.Instructions),
            Vitals = routine.Type == RoutineType.Vitals ? routine.Vitals : null,
        },
        // Só chega aqui o "input": null, que o RespectNullableAnnotations não barra num parâmetro genérico.
        _ => throw new ApiError(400, "validation", "Confira os dados enviados."),
    };

    public static Dictionary<string, string[]> Validate(PlanData data)
    {
        var errors = new Dictionary<string, string[]>();
        void Check(bool valid, string field, string message)
        {
            if (!valid)
            {
                errors[$"input.{field}"] = [message];
            }
        }

        void CheckLength(string? text, int max, string field) =>
            Check(text is null || text.Length <= max, field, $"Use até {max} caracteres.");

        Check(data.Name.Length > 0, "name", "Escreva o nome.");
        CheckLength(data.Name, 120, "name");
        Check(
            data.LateToleranceMinutes is >= 0 and <= MaxTolerance, "lateToleranceMinutes",
            "Informe a tolerância em minutos, até 24 horas.");
        switch (data)
        {
            case MedicationData medication:
                CheckLength(medication.Strength, 60, "strength");
                CheckLength(medication.PrescribedBy, 120, "prescribedBy");
                CheckLength(medication.Notes, 1000, "notes");
                Check(IsPositive(medication.Amount), "amount", "Informe a quantidade por dose.");
                switch (medication.Schedule)
                {
                    case FixedTimes { Times: var times }:
                        Check(
                            times.Length is > 0 and <= 48 && times.All(IsTime) && times.Distinct().Count() == times.Length,
                            "schedule.times", "Informe ao menos um horário, como 08:00, sem repetir.");
                        break;
                    case Interval interval:
                        Check(interval.EveryHours is >= 1 and <= 24, "schedule.everyHours", "Use de 1 a 24 horas.");
                        Check(IsTime(interval.StartsAt), "schedule.startsAt", TimeText.Message);
                        break;
                    case AsNeeded asNeeded:
                        Check(asNeeded.Reason.Length > 0, "schedule.reason", "Escreva para que serve a dose.");
                        CheckLength(asNeeded.Reason, 200, "schedule.reason");
                        Check(
                            asNeeded.MinIntervalHours is > 0 and <= MaxMinIntervalHours, "schedule.minIntervalHours",
                            $"Informe o intervalo mínimo entre doses, até {MaxMinIntervalHours} horas.");
                        Check(asNeeded.MaxPerDay >= 1, "schedule.maxPerDay", "Informe o máximo de doses por dia.");
                        break;
                    default:
                        Check(false, "schedule", "Escolha quando tomar.");
                        break;
                }

                Check(medication.Duration is Continuous or Period, "duration", "Escolha por quanto tempo.");
                CheckDays(medication.Days, "days");
                break;
            case RoutineItemData routine:
                CheckLength(routine.Instructions, 1000, "instructions");
                switch (routine.Timing)
                {
                    case FixedTime fixedTime:
                        Check(IsTime(fixedTime.Time), "timing.time", TimeText.Message);
                        break;
                    case TimeWindow window:
                        // Terminando antes de começar, a janela acaba no dia seguinte.
                        Check(
                            IsTime(window.From) && IsTime(window.To) && window.From != window.To,
                            "timing", "A janela precisa terminar em um horário diferente do começo.");
                        break;
                    default:
                        Check(false, "timing", "Escolha o horário.");
                        break;
                }

                if (routine.Recurrence is not Once)
                {
                    CheckDays(routine.Recurrence, "recurrence");
                }

                if (routine.Type == RoutineType.Vitals)
                {
                    CheckVitals(routine.Vitals);
                }

                break;
        }

        return errors;

        void CheckDays(Days days, string field)
        {
            switch (days)
            {
                case Weekdays weekdays:
                    Check(
                        weekdays.Days.Length > 0 && weekdays.Days.All(day => day is >= 0 and <= 6), field,
                        "Escolha ao menos um dia da semana.");
                    break;
                case EveryNDays everyNDays:
                    Check(everyNDays.Every >= 2, field, "Em \"a cada N dias\", N precisa ser 2 ou mais.");
                    break;
                case not EveryDay:
                    Check(false, field, "Escolha os dias.");
                    break;
            }
        }

        void CheckVitals(Vitals? vitals)
        {
            if (vitals is not { Measure.Length: > 0 })
            {
                Check(false, "vitals", "Escolha o que medir.");
                return;
            }

            Check(
                vitals.Critical.Values.All(limits => limits is not null
                    && new[] { limits.Min, limits.Max, limits.Diastolic }.All(
                        value => value is null || double.IsFinite(value.Value))),
                "vitals.critical", "Confira os limites.");
            Check(
                !vitals.Measure.Contains(VitalKind.Pressure)
                || vitals.Critical.GetValueOrDefault(VitalKind.Pressure) is { Max: not null, Diastolic: not null },
                "vitals.critical", "Preencha os dois valores da pressão.");
        }
    }

    /// <summary>A primeira alergia que aparece como palavra no nome do remédio, sem caixa nem acentos.</summary>
    public static string? FindAllergy(string medicationName, IEnumerable<string> allergies)
    {
        var name = $" {TextWords.Of(medicationName)} ";
        return allergies.FirstOrDefault(
            allergy => TextWords.Of(allergy) is { Length: > 0 } words && name.Contains($" {words} "));
    }

    private static Days Normalize(Days days) =>
        days is Weekdays weekdays ? new Weekdays([.. weekdays.Days.Distinct().Order()]) : days;

    private static string? Optional(string? text) => string.IsNullOrWhiteSpace(text) ? null : text.Trim();

    private static bool IsTime(string? time) => time is not null && TimePattern().IsMatch(time);

    private static bool IsPositive(double number) => double.IsFinite(number) && number > 0;

    [GeneratedRegex(TimeText.Pattern)]
    private static partial Regex TimePattern();
}
