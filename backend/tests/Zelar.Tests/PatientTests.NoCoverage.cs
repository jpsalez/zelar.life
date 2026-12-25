using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;

namespace Zelar.Tests;

/// <summary>"Sem cuidador fixo": nenhuma cobertura é esperada.</summary>
public sealed partial class PatientTests
{
    private const string Daytime = """{"coverage": [{"days": [1], "from": "08:00", "to": "18:00"}]}""";

    [Fact]
    public async Task Sem_cuidador_fixo_e_gravado_na_criacao_e_na_edicao_e_nao_convive_com_faixas()
    {
        var (owner, _) = await SignUpAsync();
        var body = NewPatient();
        body["noCoverage"] = true;
        var patientId = Id(await ReadAsync(await owner.PostAsJsonAsync("/api/v1/patients", body, Cancellation)));
        var created = await GetAsync(owner, Route(patientId, "profile"));

        var refused = await PatchProfileAsync(owner, patientId, created["version"]!, Daytime);
        var covered = await ReadAsync(await PatchProfileAsync(
            owner, patientId, created["version"]!, $$"""{"noCoverage": false, {{Daytime[1..]}}"""));
        var together = await PatchProfileAsync(owner, patientId, covered["version"]!, """{"noCoverage": true}""");
        var cleared = await ReadAsync(await PatchProfileAsync(
            owner, patientId, covered["version"]!, """{"noCoverage": true, "coverage": []}"""));

        Assert.True(created["noCoverage"]!.GetValue<bool>());
        var problem = await AssertErrorAsync(refused, HttpStatusCode.BadRequest, "validation");
        Assert.True(problem.GetProperty("errors").TryGetProperty("noCoverage", out _));
        Assert.False(covered["noCoverage"]!.GetValue<bool>());
        await AssertErrorAsync(together, HttpStatusCode.BadRequest, "validation");
        Assert.True(cleared["noCoverage"]!.GetValue<bool>());
        Assert.Empty(cleared["coverage"]!.AsArray());
    }

    [Fact]
    public async Task Sem_cuidador_fixo_nao_ha_horario_vago_na_escala_nem_aviso_de_turno_vago()
    {
        var team = await TeamAsync();
        Assert.NotEmpty((await GetScheduleAsync(team.Owner, team.PatientId, 2, 4))["gaps"]!.AsArray());
        await SetNoCoverageAsync(team.Owner, team.PatientId);

        await RunJobsAsync();

        Assert.Empty((await GetScheduleAsync(team.Owner, team.PatientId, 2, 4))["gaps"]!.AsArray());
        Assert.Empty(await KindsOfAsync(team.Caregiver, "shift_vacant"));
        Assert.Empty((await GetAsync(team.Caregiver, "/api/v1/me/agenda?from=2030-01-02&to=2030-01-04"))["open"]!
            .AsArray());
    }

    [Fact]
    public async Task C9_1_Sem_cuidador_fixo_o_relatorio_nao_conta_horario_sem_ninguem()
    {
        var team = await TeamAsync();
        await SetNoCoverageAsync(team.Owner, team.PatientId);
        await AfterTheSeedWeekAsync(team.Owner);
        await UsingDatabaseAsync(async database =>
        {
            database.Add(SeededShift(team, 4, 8, 10, 15, 16));
            await database.SaveChangesAsync(Cancellation);
        });

        var report = await ReadAsync(await PostReportAsync(
            team.Owner, team.PatientId, ReportRequest("care", 3, 4, allowIncomplete: true)));

        Assert.Equal(["Turnos realizados = 1", "Horas de turno = 1 h 00"], Facts(report, "shifts"));
    }

    private static async Task SetNoCoverageAsync(HttpClient owner, Guid patientId)
    {
        var version = (await GetAsync(owner, Route(patientId, "profile")))["version"]!;
        await ReadAsync(await PatchProfileAsync(owner, patientId, version, """{"noCoverage": true}"""));
    }
}
