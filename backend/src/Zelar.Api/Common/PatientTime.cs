using System.Globalization;

namespace Zelar.Api.Common;

public static class PatientTime
{
    /// <summary>Como "02/01 às 08:00", no fuso do paciente.</summary>
    public static string DayAndTime(DateTimeOffset instant, string timeZoneId) => TimeZoneInfo
        .ConvertTime(instant, TimeZoneInfo.FindSystemTimeZoneById(timeZoneId))
        .ToString("dd/MM 'às' HH:mm", CultureInfo.InvariantCulture);

    /// <summary>O instante sem os segundos, como a tela grava a hora.</summary>
    public static DateTimeOffset ToMinute(DateTimeOffset instant) =>
        instant.AddTicks(-(instant.Ticks % TimeSpan.TicksPerMinute));

    /// <summary>A data local de um instante, no fuso do paciente.</summary>
    public static DateOnly ToDate(DateTimeOffset instant, string timeZoneId) => DateOnly.FromDateTime(
        TimeZoneInfo.ConvertTime(instant, TimeZoneInfo.FindSystemTimeZoneById(timeZoneId)).DateTime);

    /// <summary>A hora local de um instante, como "08:00".</summary>
    public static string Clock(DateTimeOffset instant, string timeZoneId) => TimeZoneInfo
        .ConvertTime(instant, TimeZoneInfo.FindSystemTimeZoneById(timeZoneId))
        .ToString("HH:mm", CultureInfo.InvariantCulture);

    /// <summary>Instante UTC de uma data e hora locais do plano, no fuso do paciente.</summary>
    public static DateTimeOffset ToInstant(DateOnly date, TimeOnly time, string timeZoneId)
    {
        var zone = TimeZoneInfo.FindSystemTimeZoneById(timeZoneId);
        var local = date.ToDateTime(time);
        // Hora pulada pelo horário de verão: vale a primeira que existe.
        while (zone.IsInvalidTime(local))
        {
            local = local.AddMinutes(1);
        }

        // Hora repetida: o maior deslocamento é a primeira ocorrência.
        var offset = zone.IsAmbiguousTime(local)
            ? zone.GetAmbiguousTimeOffsets(local).Max()
            : zone.GetUtcOffset(local);
        return new DateTimeOffset(local, offset).ToUniversalTime();
    }
}
