using System.Net;
using System.Text.Json.Nodes;
using Zelar.Api.Modules.Handoff;
using Zelar.Api.Modules.Reports;
using Zelar.Api.Modules.Shifts;
using Zelar.Api.Modules.Team;

namespace Zelar.Tests;

public sealed partial class PatientTests
{
    private Shift SeededShift(Team team, int day, int plannedHour, double plannedHours, int? startHour, int endHour) =>
        new()
        {
            Id = Guid.CreateVersion7(),
            PatientId = team.PatientId,
            UserId = team.CaregiverId,
            LocalDate = new(2030, 1, day),
            PlannedStart = Utc(day, plannedHour),
            PlannedEnd = Utc(day, plannedHour).AddHours(plannedHours),
            StartedAt = startHour is { } started ? Utc(day, started) : null,
            EndedAt = startHour is null ? null : Utc(day, endHour),
            UpdatedAt = _clock.Now,
        };

    private async Task CoverDaytimeAsync(HttpClient owner, Guid patientId)
    {
        var version = (await GetAsync(owner, Route(patientId, "profile")))["version"]!;
        await ReadAsync(await PatchProfileAsync(
            owner, patientId, version,
            """{"coverage": [{"days": [0,1,2,3,4,5,6], "from": "08:00", "to": "18:00"}]}"""));
    }

    [Fact]
    public async Task C9_1_Sem_ninguem_conta_o_trabalhado_e_nao_o_marcado()
    {
        var team = await TeamAsync();
        await CoverDaytimeAsync(team.Owner, team.PatientId);
        await AfterTheSeedWeekAsync(team.Owner);
        await UsingDatabaseAsync(async database =>
        {
            database.AddRange(
                SeededShift(team, 3, 8, 10, null, 0),
                SeededShift(team, 4, 8, 10, 15, 16));
            await database.SaveChangesAsync(Cancellation);
        });

        var report = await ReadAsync(await PostReportAsync(
            team.Owner, team.PatientId, ReportRequest("care", 3, 4, allowIncomplete: true)));

        // Dia 3 inteiro (10 h); dia 4 das 8 às 15 (7 h) e das 16 às 18 (2 h).
        Assert.Equal(
            [
                "Turnos realizados = 1", "Horas de turno = 1 h 00", "Horários sem ninguém = 3",
                "Horas sem ninguém = 19 h 00",
            ],
            Facts(report, "shifts"));
    }

    [Fact]
    public async Task C9_1_Tarefa_registrada_por_duas_pessoas_conta_uma_vez()
    {
        var team = await TeamAsync();
        var (owner, patientId) = (team.Owner, team.PatientId);
        var lunch = await AddMealAsync(team, "12:00");
        var routine = NewRoutine("bath");
        routine["timing"] = JsonNode.Parse("""{"kind": "fixed", "time": "09:00"}""");
        var bath = Text(await AddItemAsync(owner, patientId, "routines", routine), "id");
        var (second, _) = await AddNewMemberAsync(patientId, Role.Responsible);
        await AfterTheSeedWeekAsync(owner, second);
        const string meal = """{"type": "meal", "food": "Sopa", "accepted": "all", "fluidsMl": 200}""";
        const string shower = """{"type": "bath", "kind": "shower"}""";
        foreach (var client in new[] { owner, second })
        {
            await SeedRecordAsync(
                client, patientId, Local(3, 12), meal, taskId: $"{lunch}|2030-01-03|12:00", confirmDuplicate: true);
        }

        await SeedRecordAsync(
            owner, patientId, Local(3, 9), shower, "notDone", "Recusou", $"{bath}|2030-01-03|09:00");
        await SeedRecordAsync(
            second, patientId, Local(3, 9), shower, taskId: $"{bath}|2030-01-03|09:00", confirmDuplicate: true);

        var report = await ReadAsync(await PostReportAsync(
            owner, patientId, ReportRequest("family", allowIncomplete: true)));

        Assert.Equal(
            [
                "Refeições em que comeu tudo = 1", "Líquidos nas refeições = 200 ml",
                "Líquidos por dia com registro = 200 ml", "Banhos = 1",
            ],
            Facts(report, "routine"));
        Assert.Empty(ItemTexts(report, "routine"));
    }

    [Theory]
    [InlineData(199, 200, 99)]
    [InlineData(200, 200, 100)]
    [InlineData(1, 300, 1)]
    [InlineData(0, 300, 0)]
    [InlineData(4, 9, 44)]
    public void C9_1_Adesao_so_e_cem_ou_zero_quando_e_tudo_ou_nada(int done, int total, int percent) =>
        Assert.Equal(percent, MedicalSections.Percent(done, total));

    [Fact]
    public async Task C9_1_Comportamento_corrigido_leva_a_marca()
    {
        var (team, first) = await ReportTeamAsync();
        var change = NewChange(first);
        (change["status"], change["note"], change["correctionReason"]) = ("done", "Cantou", "Faltou anotar");
        await ReadAsync(await PutRecordAsync(team.Owner, team.PatientId, first, change));

        var report = await GenerateAsync(team.Owner, team.PatientId, "family");

        Assert.Equal(["Humor habitual: Cantou (corrigido)"], ItemTexts(report, "behavior"));
    }

    [Fact]
    public async Task C9_1_Passagem_enviada_depois_do_periodo_nao_soma_um_dia()
    {
        var (team, _) = await ReportTeamAsync();
        await UsingDatabaseAsync(async database =>
        {
            var shift = SeededShift(team, 4, 20, 8, 20, 23);
            database.Add(shift);
            database.Add(new Handoff
            {
                Id = Guid.CreateVersion7(),
                PatientId = team.PatientId,
                ShiftId = shift.Id,
                FromUserId = team.CaregiverId,
                ShiftStart = Utc(4, 20),
                ShiftEnd = Utc(4, 23),
                SentAt = Utc(5, 7),
                ReceivedAt = Utc(5, 7),
                Summary = "Noite calma",
            });
            await database.SaveChangesAsync(Cancellation);
        });

        await AssertErrorAsync(
            await PostReportAsync(team.Owner, team.PatientId, ReportRequest("care", 3, 4)),
            HttpStatusCode.Conflict, "few_records");
    }

    [Fact]
    public async Task Reenviar_o_pedido_com_o_mesmo_id_devolve_o_mesmo_relatorio()
    {
        var (team, _) = await ReportTeamAsync();
        var id = Guid.CreateVersion7();
        var request = new { id, type = "family", from = "2030-01-02", to = "2030-01-07", withoutAi = true };
        var (other, _) = await SignUpAsync();
        var otherPatient = await CreatePatientAsync(other);

        var first = await ReadAsync(await PostReportAsync(team.Owner, team.PatientId, request));
        var again = await ReadAsync(await PostReportAsync(team.Owner, team.PatientId, request));

        Assert.Equal(id, Id(first));
        Assert.Equal(first.ToJsonString(), again.ToJsonString());
        Assert.Equal(1, await CountReportsAsync(team.PatientId));
        await AssertErrorAsync(
            await PostReportAsync(team.Family, team.PatientId, request), HttpStatusCode.Conflict, "id_in_use");
        await AssertErrorAsync(
            await PostReportAsync(other, otherPatient, request), HttpStatusCode.Conflict, "id_in_use");
    }

    [Fact]
    public async Task Fontes_vao_no_corpo_ate_dez_mil()
    {
        var (team, _) = await ReportTeamAsync();
        var report = await GenerateAsync(team.Owner, team.PatientId, "family");
        static string[] Ids(int count) => [.. Enumerable.Range(0, count).Select(_ => Guid.NewGuid().ToString())];

        Assert.Empty((await ReadAsync(await PostSourcesAsync(team.Owner, report, Ids(10_000)))).AsArray());
        await AssertErrorAsync(
            await PostSourcesAsync(team.Owner, report, Ids(10_001)), HttpStatusCode.BadRequest, "validation");
    }

    [Fact]
    public async Task O_fuso_do_paciente_vem_na_lista_e_na_ficha()
    {
        var (owner, _) = await SignUpAsync();
        var patientId = await CreatePatientAsync(owner);

        var list = (await GetAsync(owner, "/api/v1/patients")).AsArray();
        var profile = await GetAsync(owner, Route(patientId, "profile"));

        Assert.Equal("America/Sao_Paulo", Text(Assert.Single(list)!, "timeZone"));
        Assert.Equal("America/Sao_Paulo", Text(profile, "timeZone"));
    }
}
