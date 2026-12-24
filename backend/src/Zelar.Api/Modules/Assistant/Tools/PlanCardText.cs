using System.Globalization;
using Zelar.Api.Common;
using Zelar.Api.Modules.Plan;

namespace Zelar.Api.Modules.Assistant.Tools;

/// <summary>Um item do plano no cartão: tudo o que a confirmação grava precisa aparecer.</summary>
public static class PlanCardText
{
    public static string Of(PlanData data)
    {
        string?[] parts = data is MedicationData medication
            ?
            [
                $"{PlanText.Title(medication)}: {PlanText.Describe(medication)}",
                $"via {Route(medication.Route)}",
                CountedFrom(medication.Days),
                medication.Duration is Period period ? $"até {Day(period.Until)}" : null,
                Tolerance(data),
                medication.PrescribedBy is null ? null : $"receitado por {medication.PrescribedBy}",
                medication.Notes,
            ]
            : Routine((RoutineItemData)data);
        return string.Join(" · ", parts.Where(part => part is not null));
    }

    private static string?[] Routine(RoutineItemData routine) =>
    [
        $"Tipo: {PlanText.TypeName(routine.Type)}",
        PlanText.Describe(routine),
        CountedFrom(routine.Recurrence),
        Tolerance(routine),
        routine.Instructions,
    ];

    /// <summary>Define os dias em que cai o "a cada N dias".</summary>
    private static string? CountedFrom(Days days) => days is EveryNDays every
        ? $"contado de {every.From.ToString("dd/MM", CultureInfo.InvariantCulture)}"
        : null;

    public static string Since(string text, DateTimeOffset? effectiveFrom, string timeZoneId)
    {
        if (effectiveFrom is not { } from)
        {
            return text;
        }

        return $"{text} · a partir de {PatientTime.DayAndTime(from, timeZoneId)}";
    }

    private static string Tolerance(PlanData data) => $"tolerância de {data.LateToleranceMinutes} min";

    private static string Day(DateOnly date) => date.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture);

    private static string Route(MedicationRoute route) => route switch
    {
        MedicationRoute.Oral => "oral",
        MedicationRoute.Topical => "tópica",
        MedicationRoute.Inhaled => "inalatória",
        MedicationRoute.Sublingual => "sublingual",
        _ => "injetável",
    };
}
