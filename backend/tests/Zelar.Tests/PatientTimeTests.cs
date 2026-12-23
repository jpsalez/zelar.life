using Zelar.Api.Common;

namespace Zelar.Tests;

public class PatientTimeTests
{
    [Theory]
    [InlineData("2026-12-23", "23:30", "America/Sao_Paulo", "2026-12-24T02:30:00+00:00")]
    [InlineData("2026-12-23", "08:00", "America/Manaus", "2026-12-23T12:00:00+00:00")]
    // Meia-noite que não existiu: o horário de verão pulou de 00:00 para 01:00.
    [InlineData("2018-11-04", "00:00", "America/Sao_Paulo", "2018-11-04T03:00:00+00:00")]
    [InlineData("2018-11-04", "00:30", "America/Sao_Paulo", "2018-11-04T03:00:00+00:00")]
    // Hora repetida no fim do horário de verão: vale a primeira.
    [InlineData("2018-02-17", "23:30", "America/Sao_Paulo", "2018-02-18T01:30:00+00:00")]
    public void Plan_time_is_read_in_the_patient_time_zone(string date, string time, string zone, string instant)
    {
        var result = PatientTime.ToInstant(DateOnly.Parse(date), TimeOnly.Parse(time), zone);

        Assert.Equal(DateTimeOffset.Parse(instant), result);
    }
}
