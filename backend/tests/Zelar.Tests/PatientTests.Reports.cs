using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using Zelar.Api.Modules.Team;

namespace Zelar.Tests;

public sealed partial class PatientTests
{
    /// <summary>Um humor nos dias 2, 3 e 4.</summary>
    private async Task<(Team Team, JsonNode First)> ReportTeamAsync()
    {
        var team = await TeamAsync();
        await AfterTheSeedWeekAsync(team.Owner, team.Caregiver, team.Family);
        JsonNode? first = null;
        foreach (var day in new[] { 2, 3, 4 })
        {
            var record = await SeedRecordAsync(
                team.Owner, team.PatientId, Local(day, 9), """{"type": "mood", "mood": "normal"}""");
            first ??= record;
        }

        return (team, first!);
    }

    private Task<int> CountReportsAsync(Guid patientId) => CountAsync(
        database => database.Reports.CountAsync(report => report.PatientId == patientId, Cancellation));

    private async Task<int> CountAsync(Func<Zelar.Api.Data.ZelarDbContext, Task<int>> count)
    {
        var total = 0;
        await UsingDatabaseAsync(async database => total = await count(database));
        return total;
    }

    [Fact]
    public async Task C9_2_Cuidador_nao_gera_nem_le()
    {
        var (team, _) = await ReportTeamAsync();
        var report = await GenerateAsync(team.Owner, team.PatientId, "family");
        var (outsider, _) = await SignUpAsync();
        var (removed, removedId) = await SignUpAsync();
        await AddMemberAsync(removedId, team.PatientId, Role.Family, removedAt: _clock.Now);

        await AssertErrorAsync(
            await PostReportAsync(team.Caregiver, team.PatientId, ReportRequest("family")),
            HttpStatusCode.Forbidden, "forbidden");
        await AssertErrorAsync(
            await team.Caregiver.GetAsync(Route(team.PatientId, "reports"), Cancellation),
            HttpStatusCode.Forbidden, "forbidden");
        foreach (var client in new[] { team.Caregiver, outsider, removed })
        {
            await AssertErrorAsync(
                await PostSourcesAsync(client, report, []), HttpStatusCode.NotFound, "not_found");
            foreach (var resource in new[] { "", "/selectable-accounts" })
            {
                await AssertErrorAsync(
                    await client.GetAsync(ReportRoute(report, resource), Cancellation),
                    HttpStatusCode.NotFound, "not_found");
            }

            await AssertErrorAsync(
                await PutAccountsAsync(client, report), HttpStatusCode.NotFound, "not_found");
        }

        foreach (var client in new[] { outsider, removed })
        {
            await AssertErrorAsync(
                await PostReportAsync(client, team.PatientId, ReportRequest("family")),
                HttpStatusCode.NotFound, "not_found");
        }
    }

    [Fact]
    public async Task C9_2_Familiar_so_os_seus()
    {
        var (team, _) = await ReportTeamAsync();
        var owners = await GenerateAsync(team.Owner, team.PatientId, "family");
        var own = await GenerateAsync(team.Family, team.PatientId, "family");

        await AssertErrorAsync(
            await team.Family.GetAsync(ReportRoute(owners), Cancellation), HttpStatusCode.NotFound, "not_found");
        var list = (await GetAsync(team.Family, Route(team.PatientId, "reports"))).AsArray();
        Assert.Equal(Text(own, "id"), Text(Assert.Single(list)!, "id"));
        Assert.Equal(2, (await GetAsync(team.Owner, Route(team.PatientId, "reports"))).AsArray().Count);
        Assert.Equal(Text(own, "id"), Text(await GetAsync(team.Owner, ReportRoute(own)), "id"));

        // Quem gerou como responsável e virou familiar não alcança o que via; virar só cuidador tira todos.
        await SetRolesAsync(team.PatientId, team.OwnerId, Role.Family);
        await AssertErrorAsync(
            await team.Owner.GetAsync(ReportRoute(owners), Cancellation), HttpStatusCode.NotFound, "not_found");
        var familyId = await UserIdOfAsync(own);
        await SetRolesAsync(team.PatientId, familyId, Role.Caregiver);
        await AssertErrorAsync(
            await team.Family.GetAsync(ReportRoute(own), Cancellation), HttpStatusCode.NotFound, "not_found");
    }

    private async Task<Guid> UserIdOfAsync(JsonNode report)
    {
        var userId = Guid.Empty;
        await UsingDatabaseAsync(async database => userId = (await database.Reports.SingleAsync(
            entity => entity.Id == Id(report), Cancellation)).CreatedByUserId);
        return userId;
    }

    private Task SetRolesAsync(Guid patientId, Guid userId, Role role) => UsingDatabaseAsync(async database =>
    {
        var membership = await database.Memberships.SingleAsync(
            entity => entity.PatientId == patientId && entity.UserId == userId, Cancellation);
        membership.Roles = [role];
        await database.SaveChangesAsync(Cancellation);
    });

    [Fact]
    public async Task C9_2_Sem_passagens_para_quem_nao_cuida()
    {
        var (team, _) = await ReportTeamAsync();
        var lunch = await AddMealAsync(team, "12:00");
        await SeedRecordAsync(
            team.Owner, team.PatientId, _clock.Now,
            """{"type": "meal", "food": "Sopa", "accepted": "all", "fluidsMl": 0}""", taskId: $"{lunch}|2030-01-08|12:00");
        await LaterAsync(TimeSpan.FromDays(1), [team.Owner, team.Family]);

        var today = ReportRequest("care", 8, 8, allowIncomplete: true);

        var family = await ReadAsync(await PostReportAsync(team.Family, team.PatientId, today));
        var responsible = await ReadAsync(await PostReportAsync(team.Owner, team.PatientId, today));

        Assert.Equal(["shifts", "tasks"], BlockKeys(family));
        Assert.Equal(["shifts", "tasks", "handoffs"], BlockKeys(responsible));
    }

    [Theory]
    [InlineData("2029-10-10", "2030-01-07", true)] // 90 dias
    [InlineData("2029-10-09", "2030-01-07", false)] // 91 dias
    [InlineData("2030-01-02", "2030-01-09", false)] // amanhã
    [InlineData("2030-01-05", "2030-01-04", false)]
    public async Task C9_2_Ate_90_dias(string from, string to, bool accepted)
    {
        var (team, _) = await ReportTeamAsync();

        var response = await PostReportAsync(
            team.Owner, team.PatientId, new { type = "family", from, to, withoutAi = true });

        if (accepted)
        {
            await ReadAsync(response);
            return;
        }

        await AssertErrorAsync(response, HttpStatusCode.BadRequest, "validation");
    }

    [Fact]
    public async Task Periodo_vazio_ou_com_poucos_registros()
    {
        var (team, _) = await ReportTeamAsync();

        await AssertErrorAsync(
            await PostReportAsync(team.Owner, team.PatientId, ReportRequest("family", 5, 7)),
            HttpStatusCode.Conflict, "no_records");
        await AssertErrorAsync(
            await PostReportAsync(team.Owner, team.PatientId, ReportRequest("doctor")),
            HttpStatusCode.Conflict, "no_records");
        await AssertErrorAsync(
            await PostReportAsync(team.Owner, team.PatientId, ReportRequest("family", 3, 4)),
            HttpStatusCode.Conflict, "few_records");
        Assert.Equal(0, await CountReportsAsync(team.PatientId));
        var incomplete = await ReadAsync(await PostReportAsync(
            team.Owner, team.PatientId, ReportRequest("family", 3, 4, allowIncomplete: true)));
        Assert.True(incomplete["incomplete"]!.GetValue<bool>());
    }

    [Fact]
    public async Task Muitos_pedidos_seguidos_de_relatorio_sao_barrados()
    {
        var (team, _) = await ReportTeamAsync();
        for (var attempt = 0; attempt < 20; attempt++)
        {
            await GenerateAsync(team.Owner, team.PatientId, "family");
        }

        await AssertErrorAsync(
            await PostReportAsync(team.Owner, team.PatientId, ReportRequest("family")),
            HttpStatusCode.TooManyRequests, "rate_limited");
    }

    [Fact]
    public async Task C1_6_Com_IA_fica_indisponivel_e_sem_consentimento_sai_so_com_dados()
    {
        var (team, _) = await ReportTeamAsync();
        var request = ReportRequest("family", withoutAi: false);

        await AssertErrorAsync(
            await PostReportAsync(team.Owner, team.PatientId, request),
            HttpStatusCode.ServiceUnavailable, "ai_unavailable");
        Assert.Equal(0, await CountReportsAsync(team.PatientId));
        await ReadAsync(await team.Owner.PatchAsJsonAsync(
            Route(team.PatientId, "consent"), new { aiProcessing = false, photos = false }, Cancellation));
        var withoutConsent = await ReadAsync(await PostReportAsync(team.Owner, team.PatientId, request));
        await team.Owner.PostAsync(Route(team.PatientId, "consent/revoke"), null, Cancellation);
        var revoked = await ReadAsync(await PostReportAsync(team.Owner, team.PatientId, request));

        Assert.True(withoutConsent["withoutAi"]!.GetValue<bool>());
        Assert.True(revoked["withoutAi"]!.GetValue<bool>());
        Assert.Empty(_model.Requests);
    }

    [Fact]
    public async Task Correcao_posterior_nao_muda_o_relatorio_gerado_e_geracao_e_auditada()
    {
        var (team, first) = await ReportTeamAsync();
        var report = await GenerateAsync(team.Owner, team.PatientId, "family");
        var sources = (await AssertSourcedAsync(team.Owner, report)).ToJsonString();
        var change = NewChange(first);
        (change["status"], change["reason"], change["correctionReason"]) = ("done", null, "Estava agitada");
        change["data"] = JsonNode.Parse("""{"type": "mood", "mood": "agitated"}""");

        await ReadAsync(await PutRecordAsync(team.Owner, team.PatientId, first, change));

        var reread = await GetAsync(team.Owner, ReportRoute(report));
        Assert.Equal(report.ToJsonString(), reread.ToJsonString());
        Assert.Equal(sources, (await AssertSourcedAsync(team.Owner, report)).ToJsonString());
        var audit = (await GetAsync(team.Owner, Route(team.PatientId, "audit")))["items"]!.AsArray();
        Assert.Single(audit, entry => Text(entry!, "entityType") == "Report" && Text(entry!, "action") == "create");
        var export = await GetAsync(team.Owner, Route(team.PatientId, "export"));
        Assert.Equal(Text(report, "id"), Text(Assert.Single(export["reports"]!.AsArray())!["report"]!, "id"));
    }

    [Fact]
    public async Task Perguntas_so_no_relatorio_medico_com_versao()
    {
        var (team, _) = await ReportTeamAsync();
        await SeedRecordAsync(team.Owner, team.PatientId, Local(5, 9), """{"type": "vitals", "weight": 60}""");
        var report = await ReadAsync(await PostReportAsync(
            team.Owner, team.PatientId, ReportRequest("doctor", allowIncomplete: true)));
        var family = await GenerateAsync(team.Owner, team.PatientId, "family");
        Task<HttpResponseMessage> PutAsync(JsonNode target, params string[] questions) => team.Owner.PutAsJsonAsync(
            ReportRoute(target, "/questions"), new { questions, version = report["version"]!.GetValue<uint>() },
            Cancellation);

        var saved = await ReadAsync(await PutAsync(report, " Pode trocar o horário? "));
        var again = await ReadAsync(await PutAsync(report, "Pode trocar o horário?"));

        Assert.Equal("""["Pode trocar o hor\u00E1rio?"]""", saved["questions"]!.ToJsonString());
        Assert.Equal(saved.ToJsonString(), again.ToJsonString());
        var problem = await AssertErrorAsync(await PutAsync(report, "Outra"), HttpStatusCode.Conflict, "conflict");
        Assert.Equal(1, problem.GetProperty("current").GetProperty("questions").GetArrayLength());
        await AssertErrorAsync(await PutAsync(report, "  "), HttpStatusCode.BadRequest, "validation");
        await AssertErrorAsync(await PutAsync(family, "Outra"), HttpStatusCode.BadRequest, "validation");
    }

    [Fact]
    public async Task C8_3_Relatorio_proposto_so_sai_com_a_confirmacao()
    {
        var (team, _) = await ReportTeamAsync();
        var input = new { type = "family", from = "2030-01-02", to = "2030-01-07" };

        var refused = await ProposeAsync(team.Caregiver, team.PatientId, "propose_report", input);
        var card = await ProposeAsync(team.Owner, team.PatientId, "propose_report", input);

        Assert.Equal("no-permission", Text(refused, "kind"));
        Assert.Equal("Gerar relatório para a família", Text(card["change"]!, "title"));
        Assert.Equal("De 02/01/2030 a 07/01/2030, só com os dados", Text(card["change"]!, "after"));
        Assert.Equal(0, await CountReportsAsync(team.PatientId));
        var confirmed = await ReadAsync(await ConfirmProposalAsync(team.Owner, team.PatientId, card));
        var repeated = await ReadAsync(await ConfirmProposalAsync(team.Owner, team.PatientId, card));

        Assert.Equal(1, await CountReportsAsync(team.PatientId));
        var report = await GetAsync(team.Owner, $"/api/v1/reports/{confirmed["reportId"]}");
        Assert.Equal("family", Text(report, "type"));
        Assert.Equal(Text(confirmed, "reportId"), Text(repeated, "reportId"));
    }
}
