using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using Zelar.Api.Modules.Reports;

namespace Zelar.Tests;

public sealed partial class PatientTests
{
    private async Task<(Team Team, JsonNode Report)> NarratedReportAsync()
    {
        var (team, _) = await ReportTeamAsync();
        _model.Say(Narrative("mood", Sentence("Humor habitual em 3 dias.", "f1")));
        return (team, await ReadAsync(await PostReportAsync(team.Owner, team.PatientId, AiRequest())));
    }

    private static JsonNode FirstSentence(JsonNode report) => Block(report, "mood")["sentences"]![0]!;

    private static Task<HttpResponseMessage> PutSentenceAsync(
        HttpClient client, JsonNode report, string? text = null, bool? removed = null, Guid? sentenceId = null) =>
        client.PutAsJsonAsync(
            ReportRoute(report, $"/sentences/{sentenceId ?? Id(FirstSentence(report))}"),
            new { text, removed, version = report["version"]!.GetValue<uint>() }, Cancellation);

    [Fact]
    public async Task C9_3_Frase_editada_fica_marcada_apaga_a_revisao_e_nao_muda_o_AiDraft()
    {
        var (team, report) = await NarratedReportAsync();
        var draft = (await StoredAsync(report)).AiDraft;
        await UsingDatabaseAsync(database => database.Reports.ExecuteUpdateAsync(
            set => set.SetProperty(entity => entity.ReviewedAt, _clock.Now)
                .SetProperty(entity => entity.ReviewedByUserId, team.OwnerId),
            Cancellation));
        report = await GetAsync(team.Owner, ReportRoute(report));
        // O texto da pessoa não passa pelos filtros do agente.
        const string written = "Acho que o calor causou 99 queixas.";

        var edited = await ReadAsync(await PutSentenceAsync(team.Owner, report, $" {written} "));
        var again = await ReadAsync(await PutSentenceAsync(team.Owner, report, written));
        var second = await ReadAsync(await PutSentenceAsync(team.Owner, edited, "Outra."));

        var sentence = FirstSentence(second);
        Assert.Equal(
            ("Outra.", "Humor habitual em 3 dias."), (Text(sentence, "text"), Text(sentence, "originalText")));
        Assert.Equal(Text(second, "generatedBy"), Text(sentence, "editedBy"));
        Assert.Equal(_clock.Now, Instant(sentence, "editedAt"));
        Assert.Equal(written, Text(FirstSentence(edited), "text"));
        Assert.Equal(edited.ToJsonString(), again.ToJsonString());
        var stored = await StoredAsync(second);
        Assert.Equal(draft, stored.AiDraft);
        Assert.Null(stored.ReviewedAt);
        Assert.Null(stored.ReviewedByUserId);
        var audit = (await GetAsync(team.Owner, Route(team.PatientId, "audit"))).ToJsonString();
        Assert.DoesNotContain("calor", audit);
        Assert.DoesNotContain("calor", string.Join('\n', _logs.Lines));
    }

    [Fact]
    public async Task C9_3_Frase_tirada_volta_sem_virar_editada_e_versao_antiga_da_conflito()
    {
        var (team, report) = await NarratedReportAsync();

        var removed = await ReadAsync(await PutSentenceAsync(team.Owner, report, removed: true));
        await AssertErrorAsync(
            await PutSentenceAsync(team.Owner, report, "Outra."), HttpStatusCode.Conflict, "conflict");
        var restored = await ReadAsync(await PutSentenceAsync(team.Owner, removed, removed: false));

        Assert.True(FirstSentence(removed)["removed"]!.GetValue<bool>());
        Assert.False(FirstSentence(restored)["removed"]!.GetValue<bool>());
        Assert.Null(FirstSentence(restored)["editedBy"]);
    }

    [Fact]
    public async Task C9_3_Edicao_invalida_de_outro_relatorio_ou_sem_consentimento()
    {
        var (team, report) = await NarratedReportAsync();
        _model.Say(Narrative("mood", Sentence("Humor habitual.", "f1")));
        var other = await ReadAsync(await PostReportAsync(team.Owner, team.PatientId, AiRequest()));

        foreach (var text in new[] { "  ", new string('a', SentenceFilter.MaxLength + 1), "com \0 nulo" })
        {
            await AssertErrorAsync(
                await PutSentenceAsync(team.Owner, report, text), HttpStatusCode.BadRequest, "validation");
        }

        await AssertErrorAsync(
            await PutSentenceAsync(team.Owner, report), HttpStatusCode.BadRequest, "validation");
        foreach (var sentenceId in new[] { Id(FirstSentence(other)), Guid.NewGuid() })
        {
            await AssertErrorAsync(
                await PutSentenceAsync(team.Owner, report, "Outra.", sentenceId: sentenceId),
                HttpStatusCode.NotFound, "not_found");
        }

        await team.Owner.PostAsync(Route(team.PatientId, "consent/revoke"), null, Cancellation);
        await AssertErrorAsync(
            await PutSentenceAsync(team.Owner, report, "Outra."), HttpStatusCode.Conflict, "consent_required");
    }

    [Fact]
    public async Task C9_2_Frase_so_para_quem_alcanca_o_relatorio()
    {
        var (team, report) = await NarratedReportAsync();
        var (outsider, _) = await SignUpAsync();

        foreach (var client in new[] { team.Caregiver, team.Family, outsider })
        {
            await AssertErrorAsync(
                await PutSentenceAsync(client, report, "Outra."), HttpStatusCode.NotFound, "not_found");
        }
    }
}
