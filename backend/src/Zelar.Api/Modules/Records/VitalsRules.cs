using Zelar.Api.Modules.Plan;

namespace Zelar.Api.Modules.Records;

public static class VitalsRules
{
    // Os padrões críticos da spec 03; temperatura não tem.
    private static readonly Dictionary<VitalKind, Limits> Defaults = new()
    {
        [VitalKind.Pressure] = new(Max: 180, Diastolic: 110),
        [VitalKind.Glucose] = new(Min: 54, Max: 300),
        [VitalKind.Saturation] = new(Min: 90),
    };

    /// <summary>As faixas por campo do registro; as críticas vêm das rotinas de sinais em vigor.</summary>
    public static Dictionary<string, VitalsRange> Ranges(IEnumerable<PlanItem> items, DateTimeOffset now)
    {
        var routines = items
            .Where(item => item.Kind == PlanItemKind.Routine && item.DeletedAt is null
                && PlanRules.OnceDate(item) is null)
            .Select(item => PlanRules.InForce(item.Versions, now))
            .OfType<PlanItemVersion>()
            .Where(version => version.Status == PlanItemStatus.Active)
            .OrderByDescending(version => version.PlanVersion)
            .Select(version => ((RoutineItemData)PlanQueries.Read(PlanItemKind.Routine, version.Data)).Vitals)
            .OfType<Vitals>()
            .ToList();

        // Com a mesma medida em duas rotinas, vale a mudada por último.
        Limits Critical(VitalKind kind)
        {
            var planned = routines.FirstOrDefault(vitals => vitals.Measure.Contains(kind))
                ?.Critical.GetValueOrDefault(kind);
            var standard = Defaults.GetValueOrDefault(kind);
            return new(
                planned?.Min ?? standard?.Min, planned?.Max ?? standard?.Max,
                planned?.Diastolic ?? standard?.Diastolic);
        }

        var pressure = Critical(VitalKind.Pressure);
        var glucose = Critical(VitalKind.Glucose);
        var temperature = Critical(VitalKind.Temperature);
        var saturation = Critical(VitalKind.Saturation);
        return new()
        {
            ["systolic"] = Range(90, 139, pressure.Min, pressure.Max),
            ["diastolic"] = Range(60, 89, null, pressure.Diastolic),
            ["glucose"] = Range(70, 140, glucose.Min, glucose.Max),
            ["temperature"] = Range(36, 37.5, temperature.Min, temperature.Max),
            ["saturation"] = Range(94, 100, saturation.Min, saturation.Max),
        };
    }

    private static VitalsRange Range(double low, double high, double? min, double? max) =>
        new([low, high], min is null && max is null ? null : [min, max]);
}
