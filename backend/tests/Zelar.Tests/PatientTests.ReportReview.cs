using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json.Nodes;
using Zelar.Api.Modules.Team;

namespace Zelar.Tests;

public sealed partial class PatientTests
{
    private static Task<HttpResponseMessage> PostReviewAsync(HttpClient client, JsonNode report) =>
        client.PostAsJsonAsync(
            ReportRoute(report, "/review"), new { version = report["version"]!.GetValue<uint>() }, Cancellation);

    private static async Task<JsonNode> ReviewAsync(HttpClient client, JsonNode report) =>
        await ReadAsync(await PostReviewAsync(client, report));

    private static Task<HttpResponseMessage> GetPdfAsync(HttpClient client, JsonNode report) =>
        client.GetAsync(ReportRoute(report, "/pdf"), Cancellation);

    private static Task<HttpResponseMessage> PostLinkAsync(HttpClient client, JsonNode report) =>
        client.PostAsync(ReportRoute(report, "/link"), null, Cancellation);

    /// <summary>O texto do PDF, sem as quebras de linha que o layout faz.</summary>
    private static async Task<string> PdfTextAsync(HttpResponseMessage response)
    {
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("application/pdf", response.Content.Headers.ContentType!.MediaType);
        var bytes = await response.Content.ReadAsByteArrayAsync(Cancellation);
        Assert.Equal("%PDF", Encoding.ASCII.GetString(bytes, 0, 4));
        return PdfText.Of(bytes).Replace("\n", "").Replace(" ", "");
    }

    private static void AssertPdfHas(string pdf, params string[] texts) =>
        Assert.All(texts, text => Assert.Contains(text.Replace(" ", ""), pdf));

    [Fact]
    public async Task C9_2_Sem_revisao_nao_baixa_nem_cria_link()
    {
        var (team, _) = await ReportTeamAsync();
        var report = await GenerateAsync(team.Owner, team.PatientId, "family");

        await AssertErrorAsync(
            await GetPdfAsync(team.Owner, report), HttpStatusCode.Conflict, "review_required");
        await AssertErrorAsync(
            await PostLinkAsync(team.Owner, report), HttpStatusCode.Conflict, "review_required");
        var stale = report.DeepClone();
        stale["version"] = report["version"]!.GetValue<uint>() + 1;
        await AssertErrorAsync(await PostReviewAsync(team.Owner, stale), HttpStatusCode.Conflict, "conflict");

        var reviewed = await ReviewAsync(team.Owner, report);
        _clock.Now += TimeSpan.FromMinutes(5);
        var again = await ReviewAsync(team.Owner, report);

        Assert.Equal(Text(reviewed, "generatedBy"), Text(reviewed, "reviewedBy"));
        Assert.Equal(_clock.Now.AddMinutes(-5), Instant(reviewed, "reviewedAt"));
        Assert.Equal(reviewed.ToJsonString(), again.ToJsonString());
    }

    [Fact]
    public async Task C9_2_Cada_um_so_confere_e_baixa_o_que_alcanca()
    {
        var (team, _) = await ReportTeamAsync();
        var report = await ReviewAsync(team.Owner, await GenerateAsync(team.Owner, team.PatientId, "family"));
        var (outsider, _) = await SignUpAsync();
        var (removed, removedId) = await SignUpAsync();
        await AddMemberAsync(removedId, team.PatientId, Role.Family, removedAt: _clock.Now);

        foreach (var client in new[] { team.Family, team.Caregiver, outsider, removed })
        {
            foreach (var response in new[]
            {
                await PostReviewAsync(client, report),
                await GetPdfAsync(client, report),
                await PostLinkAsync(client, report),
                await client.DeleteAsync(ReportRoute(report, "/link"), Cancellation),
            })
            {
                await AssertErrorAsync(response, HttpStatusCode.NotFound, "not_found");
            }
        }
    }

    [Fact]
    public async Task C9_3_Pdf_leva_o_conferido_sem_as_frases_tiradas()
    {
        var (team, _) = await ReportTeamAsync();
        _model.Say(Narrative(
            "mood", Sentence("Humor habitual em 3 dias.", "f1"), Sentence("Humor habitual no período.", "f1")));
        var report = await ReadAsync(await PostReportAsync(team.Owner, team.PatientId, AiRequest()));
        report = await ReadAsync(await PutSentenceAsync(team.Owner, report, removed: true));
        var second = Id(Block(report, "mood")["sentences"]![1]!);
        // Marcação e emoji entram como texto; o que a fonte não desenha não derruba o PDF.
        report = await ReadAsync(await PutSentenceAsync(
            team.Owner, report, "<b>Ação</b> à noite 😀", sentenceId: second));
        report = await ReviewAsync(team.Owner, report);

        var response = await GetPdfAsync(team.Owner, report);
        var pdf = await PdfTextAsync(response);

        AssertPdfHas(
            pdf, "Relatório para a família", "<b>Ação</b> à noite", "horário de Brasília", "Humor",
            $"Texto feito por IA e conferido por {Text(report, "reviewedBy")} em 08/01/2030.",
            "Fontes: registros do Zelar.", "não é um laudo", "Nada marcado.");
        Assert.DoesNotContain("em3dias", pdf);
        Assert.DoesNotContain("editada", pdf);
        var disposition = response.Content.Headers.ContentDisposition!;
        Assert.Equal("attachment", disposition.DispositionType);
        Assert.Equal("Relatório para a família · Dona Maria · 2 jan–7 jan.pdf", disposition.FileNameStar);
        Assert.True(response.Headers.CacheControl!.NoStore);
        Assert.Equal("nosniff", Assert.Single(response.Headers.GetValues("X-Content-Type-Options")));
    }

    [Fact]
    public async Task C9_3_Pdf_do_medico_traz_o_grafico_as_perguntas_e_o_valor_fora_da_faixa()
    {
        var (team, _) = await ReportTeamAsync();
        foreach (var (day, value) in new[] { (2, 110), (3, 290), (4, 120) })
        {
            await SeedRecordAsync(
                team.Owner, team.PatientId, Local(day, 8), $$"""{"type": "vitals", "glucose": {{value}}}""");
        }

        var report = await GenerateAsync(team.Owner, team.PatientId, "doctor");
        report = await ReadAsync(await team.Owner.PutAsJsonAsync(
            ReportRoute(report, "/questions"),
            new { questions = new[] { "Posso trocar o horário?" }, version = report["version"]!.GetValue<uint>() },
            Cancellation));
        report = await ReviewAsync(team.Owner, report);

        var pdf = await PdfTextAsync(await GetPdfAsync(team.Owner, report));

        AssertPdfHas(
            pdf, "Sinais vitais", "faixa normal", "290", "Posso trocar o horário?",
            $"Conferido por {Text(report, "reviewedBy")}", "Sem registros neste período.");
        Assert.DoesNotContain("feitoporIA", pdf);
    }

    [Fact]
    public async Task C9_2_Mudar_depois_de_conferido_desmarca_e_cancela_o_link()
    {
        var (team, report) = await NarratedReportAsync();
        var account = await SeedAccountAsync(team.PatientId, team.CaregiverId, "Gritou comigo", 3);
        var changes = new Func<JsonNode, Task<HttpResponseMessage>>[]
        {
            current => PutSentenceAsync(team.Owner, current, "Outra."),
            current => PutSentenceAsync(team.Owner, current, removed: true),
            current => PutAccountsAsync(team.Owner, current, account),
        };

        foreach (var change in changes)
        {
            report = await ReviewAsync(team.Owner, report);
            var linked = await ReadAsync(await PostLinkAsync(team.Owner, report));
            var url = Text(linked["link"]!, "url");

            report = await ReadAsync(await change(linked));

            Assert.Null(report["reviewedAt"]);
            Assert.Null(report["link"]);
            await AssertGoneAsync(url);
            await AssertErrorAsync(
                await GetPdfAsync(team.Owner, report), HttpStatusCode.Conflict, "review_required");
        }
    }

    [Fact]
    public async Task C9_3a_Relato_apagado_depois_de_conferido_continua_no_pdf()
    {
        var (team, _) = await ReportTeamAsync();
        var account = await SeedAccountAsync(team.PatientId, team.CaregiverId, "Gritou comigo", 3);
        var report = await GenerateAsync(team.Owner, team.PatientId, "family");
        report = await ReviewAsync(
            team.Owner, await ReadAsync(await PutAccountsAsync(team.Owner, report, account)));

        await UsingDatabaseAsync(async database =>
        {
            database.Remove((await database.Accounts.FindAsync([account], Cancellation))!);
            await database.SaveChangesAsync(Cancellation);
        });

        AssertPdfHas(await PdfTextAsync(await GetPdfAsync(team.Owner, report)), "Gritou comigo", "Joana");
    }
}
