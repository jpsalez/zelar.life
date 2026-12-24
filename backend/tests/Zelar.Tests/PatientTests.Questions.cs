using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using Zelar.Api.Modules.Team;

namespace Zelar.Tests;

/// <summary>Dúvidas e "Sugerir ao responsável".</summary>
public sealed partial class PatientTests
{
    [Fact]
    public async Task C6_Duvida_e_resposta_destinatarios()
    {
        var team = await TeamAsync();
        var draft = NewQuestion();

        var created = await PostQuestionAsync(team.Family, team.PatientId, draft);
        var again = await PostQuestionAsync(team.Family, team.PatientId, draft);

        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        Assert.Equal(HttpStatusCode.OK, again.StatusCode);
        var item = Assert.Single(await InboxAsync(team.Owner));
        Assert.DoesNotContain("segredo", item.ToJsonString());
        Assert.Empty(await NoticeKindsAsync(team.Caregiver));

        await ReadAsync(await AnswerQuestionAsync(team.Owner, team.PatientId, draft, "Pode"));

        Assert.Empty(await NoticeKindsAsync(team.Owner));
        Assert.Equal(["question_answered"], await NoticeKindsAsync(team.Family));
    }

    [Fact]
    public async Task C2_2_So_responsavel_responde()
    {
        var team = await TeamAsync();
        var question = await AskAsync(team.Caregiver, team.PatientId);

        foreach (var client in new[] { team.Caregiver, team.Family })
        {
            await AssertErrorAsync(
                await AnswerQuestionAsync(client, team.PatientId, question, "Pode"),
                HttpStatusCode.Forbidden, "forbidden");
        }

        var answered = await ReadAsync(await AnswerQuestionAsync(team.Owner, team.PatientId, question, "Pode"));
        await ReadAsync(await AnswerQuestionAsync(team.Owner, team.PatientId, question, "Pode"));

        Assert.Equal("Pode", Text(answered["answer"]!, "text"));
        await AssertErrorAsync(
            await AnswerQuestionAsync(team.Owner, team.PatientId, question, "Não pode"),
            HttpStatusCode.Conflict, "question_already_answered");
    }

    [Fact]
    public async Task Duas_respostas_simultaneas_vale_uma()
    {
        var team = await TeamAsync();
        var (responsible, _) = await AddNewMemberAsync(team.PatientId, Role.Responsible);
        var question = await AskAsync(team.Caregiver, team.PatientId);

        var responses = await Task.WhenAll(
            AnswerQuestionAsync(team.Owner, team.PatientId, question, "Sim"),
            AnswerQuestionAsync(responsible, team.PatientId, question, "Não"));

        Assert.Equal(
            [HttpStatusCode.OK, HttpStatusCode.Conflict],
            responses.Select(response => response.StatusCode).Order());
    }

    [Fact]
    public async Task Responsavel_ve_todas_as_duvidas_e_os_demais_as_proprias()
    {
        var team = await TeamAsync();
        await AskAsync(team.Caregiver, team.PatientId);
        await AskAsync(team.Family, team.PatientId);
        var (stranger, _) = await SignUpAsync();

        Assert.Equal(2, (await GetAsync(team.Owner, Route(team.PatientId, "questions"))).AsArray().Count);
        Assert.Single((await GetAsync(team.Family, Route(team.PatientId, "questions"))).AsArray());
        await AssertErrorAsync(
            await stranger.GetAsync(Route(team.PatientId, "questions"), Cancellation),
            HttpStatusCode.NotFound, "not_found");
        await AssertErrorAsync(
            await PostQuestionAsync(stranger, team.PatientId, NewQuestion()),
            HttpStatusCode.NotFound, "not_found");
    }

    [Fact]
    public async Task Duvida_sem_consentimento_ou_sem_texto_e_recusada()
    {
        var team = await TeamAsync();
        var empty = NewQuestion();
        empty["text"] = "  ";
        await AssertErrorAsync(
            await PostQuestionAsync(team.Owner, team.PatientId, empty), HttpStatusCode.BadRequest, "validation");

        Assert.True((await team.Owner.PostAsync(Route(team.PatientId, "consent/revoke"), null, Cancellation))
            .IsSuccessStatusCode);

        await AssertErrorAsync(
            await PostQuestionAsync(team.Owner, team.PatientId, NewQuestion()),
            HttpStatusCode.Conflict, "consent_required");
    }

    [Fact]
    public async Task Duvida_sem_resposta_vira_pendencia_da_passagem()
    {
        var care = await CareAsync();
        var question = await AskAsync(care.Caregiver, care.PatientId);

        await ReadAsync(await EndAsync(care, NewEnd(note: null)));
        var handoff = await ToReceiveAsync(care.Owner, care.PatientId);

        var pending = handoff["pending"]!.AsArray().Single(item => Text(item!, "kind") == "question")!;
        Assert.Equal(Text(question, "id"), Text(pending, "id"));
        Assert.DoesNotContain("segredo", pending.ToJsonString());
    }

    [Fact]
    public async Task C9_5_Exportacao_inclui_duvidas_e_avisos()
    {
        var team = await TeamAsync();
        await AskAsync(team.Caregiver, team.PatientId);

        var export = await GetAsync(team.Owner, Route(team.PatientId, "export"));

        Assert.Single(export["questions"]!.AsArray());
        Assert.Single(export["notices"]!.AsArray());
        Assert.Empty(export["careSignals"]!.AsArray());
    }

    private static JsonObject NewQuestion() =>
        new() { ["id"] = Guid.CreateVersion7(), ["text"] = "Posso dar o remédio? segredo" };

    private static Task<HttpResponseMessage> PostQuestionAsync(
        HttpClient client, Guid patientId, JsonObject question) =>
        client.PostAsJsonAsync(Route(patientId, "questions"), question, Cancellation);

    private static async Task<JsonNode> AskAsync(HttpClient client, Guid patientId) =>
        await ReadAsync(await PostQuestionAsync(client, patientId, NewQuestion()));

    private static Task<HttpResponseMessage> AnswerQuestionAsync(
        HttpClient client, Guid patientId, JsonNode question, string text) =>
        client.PostAsJsonAsync(
            Route(patientId, $"questions/{Id(question)}/answer"), new { text }, Cancellation);
}
