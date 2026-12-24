using System.Globalization;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Zelar.Api.Common;
using Zelar.Api.Data;

namespace Zelar.Api.Modules.Shifts;

/// <summary>A planilha dos turnos realizados (contrato 5.11).</summary>
public static class ShiftExport
{
    public const int MaxDays = 366;

    private static readonly string[] Header =
    [
        "Nome", "Data", "Início", "Fim", "Duração", "Início previsto", "Fim previsto", "Fora da escala",
        "Encerrado pelo sistema",
    ];

    public static async Task<byte[]> CsvAsync(
        ZelarDbContext database, Guid actorId, Guid patientId, DateOnly from, DateOnly to, DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        await using var transaction = await database.Database.BeginTransactionAsync(cancellationToken);
        var patient = await PatientAccess.LockAsync(
            database, actorId, patientId, Permission.ExportShifts, cancellationToken);
        database.AddAudit(patientId, actorId, "export", nameof(Shift), patientId, now);
        await database.SaveChangesAsync(cancellationToken);
        var period = ScheduleQueries.Days(from, to, patient.TimeZone);
        var rows = await (
            from shift in database.Shifts
            where shift.PatientId == patientId && shift.EndedAt != null && shift.CanceledAt == null
                && shift.StartedAt >= period.Start && shift.StartedAt < period.End
            join user in database.Users on shift.UserId equals user.Id
            orderby shift.StartedAt, shift.Id
            select new { Shift = shift, user.Name })
            .ToListAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        var zone = TimeZoneInfo.FindSystemTimeZoneById(patient.TimeZone);
        return Write(rows.Select(row => Line(row.Shift, row.Name, zone)));
    }

    private static string[] Line(Shift shift, string name, TimeZoneInfo zone)
    {
        string Local(DateTimeOffset? instant, string format = "dd/MM/yyyy HH:mm") => instant is { } value
            ? TimeZoneInfo.ConvertTime(value, zone).ToString(format, CultureInfo.InvariantCulture)
            : "";
        static string YesNo(bool value) => value ? "Sim" : "Não";

        // Sobre os minutos mostrados, sem os segundos, para a conta bater na planilha.
        var duration = TimeSpan.FromMinutes(
            shift.EndedAt!.Value.UtcTicks / TimeSpan.TicksPerMinute
            - shift.StartedAt!.Value.UtcTicks / TimeSpan.TicksPerMinute);
        return
        [
            name, Local(shift.StartedAt, "dd/MM/yyyy"), Local(shift.StartedAt), Local(shift.EndedAt),
            $"{(int)duration.TotalHours:00}:{duration.Minutes:00}", Local(shift.PlannedStart),
            Local(shift.PlannedEnd), YesNo(shift.Unscheduled), YesNo(shift.AutoClosed),
        ];
    }

    /// <summary>Com BOM e ponto e vírgula, para o Excel em português abrir direto.</summary>
    private static byte[] Write(IEnumerable<string[]> lines)
    {
        var text = new StringBuilder("Não é folha de ponto.\r\n");
        foreach (var line in lines.Prepend(Header))
        {
            text.AppendJoin(';', line.Select(Cell)).Append("\r\n");
        }

        return [.. Encoding.UTF8.Preamble, .. Encoding.UTF8.GetBytes(text.ToString())];
    }

    /// <summary>O apóstrofo impede que a planilha execute o texto como fórmula.</summary>
    private static string Cell(string value)
    {
        if (value.Length > 0 && "=+-@\t\r".Contains(value[0]))
        {
            value = "'" + value;
        }

        return value.AsSpan().IndexOfAny(";\"\r\n") >= 0 ? $"\"{value.Replace("\"", "\"\"")}\"" : value;
    }
}
