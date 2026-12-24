using System.Net;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Zelar.Api.Modules.Shifts;
using Zelar.Api.Modules.Team;

namespace Zelar.Tests;

public sealed partial class PatientTests
{
    private const string January = "shifts/export?from=2030-01-01&to=2030-02-01";

    private const string CsvTitle =
        "Não é folha de ponto.\r\n"
        + "Nome;Data;Início;Fim;Duração;Início previsto;Fim previsto;Fora da escala;Encerrado pelo sistema\r\n";

    [Fact]
    public async Task C5_11_Exporta_so_realizados()
    {
        var (owner, patientId, _, caregiverId) = await CareTeamAsync(Role.Caregiver);
        await RenameAsync(caregiverId, "Ana Souza");
        var (otherOwner, _) = await SignUpAsync();
        var otherPatientId = await CreatePatientAsync(otherOwner);
        var done = Worked(patientId, caregiverId, Local(1, 22).AddSeconds(59), Local(2, 6).AddMinutes(5));
        var ahead = Local(3, 8).ToUniversalTime();
        var running = ScheduledShift(patientId, caregiverId, ahead, startedAt: ahead);
        await AddShiftsAsync(
            done, running, ScheduledShift(patientId, caregiverId, ahead.AddDays(1)),
            Worked(otherPatientId, caregiverId, Local(5, 8), Local(5, 16)),
            Worked(patientId, caregiverId, Local(1, 8).AddMonths(1), Local(1, 16).AddMonths(1)));

        var response = await owner.GetAsync(Route(patientId, January), Cancellation);
        var data = await owner.GetAsync(Route(patientId, "export"), Cancellation);
        var bytes = await response.Content.ReadAsByteArrayAsync(Cancellation);

        Assert.Equal("no-store, private", response.Headers.CacheControl!.ToString());
        Assert.Equal("no-store, private", data.Headers.CacheControl!.ToString());
        await UsingDatabaseAsync(async database => Assert.True(await database.AuditEntries.AnyAsync(
            entry => entry.PatientId == patientId && entry.Action == "export" && entry.EntityType == nameof(Shift),
            Cancellation)));
        Assert.Equal("text/csv", response.Content.Headers.ContentType!.MediaType);
        Assert.Equal(Encoding.UTF8.Preamble.ToArray(), bytes[..3]);
        Assert.Equal(
            CsvTitle + "Ana Souza;01/01/2030;01/01/2030 22:00;02/01/2030 06:05;08:05;"
            + "01/01/2030 22:00;02/01/2030 06:00;Não;Não\r\n",
            Encoding.UTF8.GetString(bytes[3..]));
    }

    [Theory]
    [InlineData("=1+1", "'=1+1")]
    [InlineData("+55", "'+55")]
    [InlineData("-2", "'-2")]
    [InlineData("@SUM(A1)", "'@SUM(A1)")]
    [InlineData("=A1;\"B\"", "\"'=A1;\"\"B\"\"\"")]
    public async Task Planilha_nao_executa_o_nome_como_formula(string name, string cell)
    {
        var (owner, patientId, _, caregiverId) = await CareTeamAsync(Role.Caregiver);
        await RenameAsync(caregiverId, name);
        await AddShiftsAsync(Worked(patientId, caregiverId, Local(1, 8), Local(1, 16)));

        var csv = await owner.GetStringAsync(Route(patientId, January), Cancellation);

        Assert.Contains($"\r\n{cell};01/01/2030;", csv);
    }

    [Fact]
    public async Task So_o_responsavel_exporta_os_turnos()
    {
        var (owner, patientId, caregiver, _) = await CareTeamAsync(Role.Caregiver);
        var (family, _) = await AddNewMemberAsync(patientId, Role.Family);
        var (stranger, _) = await SignUpAsync();
        var route = Route(patientId, January);

        await AssertErrorAsync(
            await caregiver.GetAsync(route, Cancellation), HttpStatusCode.Forbidden, "forbidden");
        await AssertErrorAsync(await family.GetAsync(route, Cancellation), HttpStatusCode.Forbidden, "forbidden");
        await AssertErrorAsync(await stranger.GetAsync(route, Cancellation), HttpStatusCode.NotFound, "not_found");
        await AssertErrorAsync(
            await owner.GetAsync(Route(patientId, "shifts/export?from=2030-01-01&to=2031-01-03"), Cancellation),
            HttpStatusCode.BadRequest, "validation");
    }

    private static Shift Worked(Guid patientId, Guid userId, DateTimeOffset start, DateTimeOffset end)
    {
        var shift = ScheduledShift(patientId, userId, start.ToUniversalTime(), startedAt: start.ToUniversalTime());
        shift.EndedAt = end.ToUniversalTime();
        return shift;
    }

    private Task AddShiftsAsync(params Shift[] shifts) =>
        UsingDatabaseAsync(async database =>
        {
            database.AddRange(shifts);
            await database.SaveChangesAsync(Cancellation);
        });

    private Task RenameAsync(Guid userId, string name) =>
        UsingDatabaseAsync(async database => await database.Users
            .Where(user => user.Id == userId)
            .ExecuteUpdateAsync(set => set.SetProperty(user => user.Name, name), Cancellation));
}
