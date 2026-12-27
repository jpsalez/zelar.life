using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using Zelar.Api.Modules.Team;

namespace Zelar.Tests;

public sealed partial class PatientTests
{
    /// <summary>Sem conta, como quem recebeu o link.</summary>
    private async Task<HttpResponseMessage> OpenAsync(string url)
    {
        using var anonymous = _api.CreateClient();
        return await anonymous.GetAsync(new Uri(url).AbsolutePath, Cancellation);
    }

    private async Task AssertGoneAsync(string url)
    {
        var response = await OpenAsync(url);
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("Este link não vale mais.", await response.Content.ReadAsStringAsync(Cancellation));
        AssertPrivate(response);
    }

    private static void AssertPrivate(HttpResponseMessage response)
    {
        Assert.Equal("no-store", response.Headers.CacheControl!.ToString());
        Assert.Equal("noindex", Assert.Single(response.Headers.GetValues("X-Robots-Tag")));
        Assert.Equal("no-referrer", Assert.Single(response.Headers.GetValues("Referrer-Policy")));
        Assert.Equal("nosniff", Assert.Single(response.Headers.GetValues("X-Content-Type-Options")));
    }

    private async Task<(JsonNode Report, string Url)> LinkedAsync(HttpClient client, Guid patientId)
    {
        var report = await ReviewAsync(client, await GenerateAsync(client, patientId, "family"));
        var linked = await ReadAsync(await PostLinkAsync(client, report));
        return (linked, Text(linked["link"]!, "url"));
    }

    [Fact]
    public async Task C9_2_Link_abre_sem_login_e_o_uso_fica_na_auditoria_sem_ator()
    {
        var (team, _) = await ReportTeamAsync();

        var (report, url) = await LinkedAsync(team.Owner, team.PatientId);
        var response = await OpenAsync(url);

        Assert.StartsWith("http://localhost:5173/r/", url);
        Assert.Equal(_clock.Now.AddDays(7), Instant(report["link"]!, "expiresAt"));
        AssertPdfHas(await PdfTextAsync(response), "Relatório para a família");
        AssertPrivate(response);
        Assert.Equal("inline", response.Content.Headers.ContentDisposition!.DispositionType);
        Assert.Equal(url, Text((await GetAsync(team.Owner, ReportRoute(report)))["link"]!, "url"));
        await UsingDatabaseAsync(async database =>
        {
            var entries = await database.AuditEntries
                .Where(entry => entry.PatientId == team.PatientId && entry.EntityType == "ReportLink")
                .OrderBy(entry => entry.At).ThenBy(entry => entry.Id)
                .ToListAsync(Cancellation);
            Assert.Equal(["create", "use"], entries.Select(entry => entry.Action));
            Assert.Null(entries[1].ActorUserId);
            Assert.DoesNotContain(url.Split('/')[^1], string.Join(' ', entries.Select(entry => entry.After)));
        });
    }

    [Fact]
    public async Task C9_2_Link_adulterado_nao_abre()
    {
        var (team, _) = await ReportTeamAsync();
        var (_, url) = await LinkedAsync(team.Owner, team.PatientId);
        var token = url.Split('/')[^1];
        var prefix = url[..^token.Length];

        foreach (var position in new[] { 0, 10, 25, token.Length - 1 })
        {
            var changed = token.ToCharArray();
            changed[position] = changed[position] == 'A' ? 'B' : 'A';
            await AssertGoneAsync(prefix + new string(changed));
        }

        await AssertGoneAsync(prefix + token[..^4]);
        await AssertGoneAsync(prefix + "abc");
        await AssertGoneAsync(prefix + new string('*', token.Length));
        // Espaços e quebras, que o decodificador de base64 ignoraria.
        foreach (var blank in new[] { "%20", "%09", "%0D%0A" })
        {
            await AssertGoneAsync(prefix + token[..10] + blank + token[10..]);
            await AssertGoneAsync(prefix + token + blank);
        }
    }

    [Fact]
    public async Task C9_2_Link_7_dias()
    {
        var (team, _) = await ReportTeamAsync();
        var (report, url) = await LinkedAsync(team.Owner, team.PatientId);

        _clock.Now += TimeSpan.FromDays(7) - TimeSpan.FromSeconds(1);
        Assert.Equal(HttpStatusCode.OK, (await OpenAsync(url)).StatusCode);
        _clock.Now += TimeSpan.FromSeconds(1);

        await AssertGoneAsync(url);
        await LaterAsync(TimeSpan.Zero, [team.Owner]);
        Assert.Null((await GetAsync(team.Owner, ReportRoute(report)))["link"]);
    }

    [Fact]
    public async Task C9_2_Cancelar_e_criar_de_novo_derrubam_o_anterior()
    {
        var (team, _) = await ReportTeamAsync();
        var (report, first) = await LinkedAsync(team.Owner, team.PatientId);

        _clock.Now += TimeSpan.FromMinutes(1);
        var second = Text((await ReadAsync(await PostLinkAsync(team.Owner, report)))["link"]!, "url");
        await AssertGoneAsync(first);
        Assert.Equal(HttpStatusCode.OK, (await OpenAsync(second)).StatusCode);

        for (var attempt = 0; attempt < 2; attempt++)
        {
            var revoked = await ReadAsync(
                await team.Owner.DeleteAsync(ReportRoute(report, "/link"), Cancellation));
            Assert.Null(revoked["link"]);
        }

        await AssertGoneAsync(second);
        // Cada cancelamento entra uma vez; o repetido não.
        Assert.Equal(2, await CountAsync(database => database.AuditEntries.CountAsync(
            entry => entry.PatientId == team.PatientId && entry.Action == "revoke", Cancellation)));
    }

    [Theory]
    [InlineData("roles")]
    [InlineData("remove")]
    [InlineData("leave")]
    public async Task C9_2_Perdeu_acesso_cancela_link(string loss)
    {
        var (team, _) = await ReportTeamAsync();
        var (_, url) = await LinkedAsync(team.Family, team.PatientId);
        var (_, owners) = await LinkedAsync(team.Owner, team.PatientId);
        var familyId = await FamilyIdAsync(team);
        var member = Route(team.PatientId, $"members/{familyId}");

        var response = loss switch
        {
            "roles" => await team.Owner.PutAsJsonAsync(
                $"{member}/roles", new { roles = new[] { "caregiver" } }, Cancellation),
            "remove" => await team.Owner.DeleteAsync(member, Cancellation),
            _ => await team.Family.PostAsync(Route(team.PatientId, "leave"), null, Cancellation),
        };

        Assert.True(response.IsSuccessStatusCode);
        await AssertGoneAsync(url);
        Assert.Equal(HttpStatusCode.OK, (await OpenAsync(owners)).StatusCode);
    }

    private async Task<Guid> FamilyIdAsync(Team team) =>
        (await GetAsync(team.Owner, Route(team.PatientId, "members"))).AsArray()
            .Where(member => member!["roles"]!.ToJsonString() == """["caregiver","family"]""")
            .Select(member => member!["id"]!.GetValue<Guid>())
            .Single();

    [Fact]
    public async Task C9_2_Quem_deixa_de_ser_responsavel_perde_os_links_do_que_nao_ve_mais()
    {
        var (team, _) = await ReportTeamAsync();
        var (second, _) = await AddNewMemberAsync(team.PatientId, Role.Responsible);
        await LaterAsync(TimeSpan.Zero, [second]);
        var (_, url) = await LinkedAsync(team.Owner, team.PatientId);

        var demoted = await second.PutAsJsonAsync(
            Route(team.PatientId, $"members/{team.OwnerId}/roles"), new { roles = new[] { "family" } },
            Cancellation);
        Assert.True(demoted.IsSuccessStatusCode);

        await AssertGoneAsync(url);
    }

    [Fact]
    public async Task C9_2_Consentimento_retirado_cancela_os_links_e_nao_cria_outro()
    {
        var (team, _) = await ReportTeamAsync();
        var (report, url) = await LinkedAsync(team.Owner, team.PatientId);

        await team.Owner.PostAsync(Route(team.PatientId, "consent/revoke"), null, Cancellation);

        await AssertGoneAsync(url);
        await AssertErrorAsync(
            await PostLinkAsync(team.Owner, report), HttpStatusCode.Conflict, "consent_required");
        AssertPdfHas(await PdfTextAsync(await GetPdfAsync(team.Owner, report)), "Humor");
    }

    [Fact]
    public async Task C9_4_Expira_em_12_meses()
    {
        var (team, _) = await ReportTeamAsync();
        var (report, _) = await LinkedAsync(team.Owner, team.PatientId);
        var expiresAt = Instant(report, "generatedAt").AddMonths(12);

        _clock.Now = expiresAt.AddDays(-1);
        await RunJobsAsync();
        Assert.Equal(1, await CountReportsAsync(team.PatientId));
        // O link criado perto do fim não passa do prazo do relatório.
        await LaterAsync(TimeSpan.Zero, [team.Owner]);
        var linked = await ReadAsync(await PostLinkAsync(team.Owner, report));
        Assert.Equal(expiresAt, Instant(linked["link"]!, "expiresAt"));
        var url = Text(linked["link"]!, "url");

        _clock.Now = expiresAt;
        await AssertGoneAsync(url);
        await RunJobsAsync();

        Assert.Equal(0, await CountReportsAsync(team.PatientId));
        Assert.Equal(0, await CountAsync(database => database.ReportLinks.CountAsync(Cancellation)));
        Assert.NotEqual(0, await CountAsync(database => database.AuditEntries.CountAsync(
            entry => entry.PatientId == team.PatientId && entry.EntityType == "Report", Cancellation)));
    }

    [Fact]
    public async Task C9_5_Exclusao_apaga_o_relatorio_e_o_link()
    {
        var (team, _) = await ReportTeamAsync();
        var (_, url) = await LinkedAsync(team.Owner, team.PatientId);
        await ReadAsync(await RequestDeletionAsync(team.Owner, team.PatientId));

        _clock.Now += TimeSpan.FromDays(7);
        await RunJobsAsync();

        await AssertGoneAsync(url);
        Assert.Equal(0, await CountAsync(database => database.ReportLinks.CountAsync(Cancellation)));
    }

    [Fact]
    public async Task C9_5_Exportacao_leva_a_revisao_e_os_links_sem_a_url()
    {
        var (team, _) = await ReportTeamAsync();
        var (report, url) = await LinkedAsync(team.Owner, team.PatientId);

        var export = await GetAsync(team.Owner, Route(team.PatientId, "export"));

        var exported = Assert.Single(export["reports"]!.AsArray())!;
        Assert.Equal(Text(report, "reviewedBy"), Text(exported["report"]!, "reviewedBy"));
        Assert.Equal(Text(report, "reviewedBy"), Text(Assert.Single(exported["links"]!.AsArray())!, "createdBy"));
        Assert.DoesNotContain(url.Split('/')[^1], export.ToJsonString());
    }

    [Fact]
    public async Task Link_publico_tem_limite_de_tentativas()
    {
        using var anonymous = _api.CreateClient();
        for (var attempt = 0; attempt < 30; attempt++)
        {
            var refused = await anonymous.GetAsync("/r/chute", Cancellation);
            Assert.Equal(HttpStatusCode.NotFound, refused.StatusCode);
        }

        await AssertErrorAsync(
            await anonymous.GetAsync("/r/chute", Cancellation), HttpStatusCode.TooManyRequests, "rate_limited");
    }
}
