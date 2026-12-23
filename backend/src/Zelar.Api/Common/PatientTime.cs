namespace Zelar.Api.Common;

public static class PatientTime
{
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
