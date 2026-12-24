using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Zelar.Api.Common;
using Zelar.Api.Modules.Assistant;
using Zelar.Api.Modules.Team;

namespace Zelar.Tests;

/// <summary>A conversa com o assistente: quem pode, o que fica gravado e o que vai ao modelo.</summary>
public sealed partial class PatientTests
{
    private readonly FakeAssistantModel _model = new();
    private readonly TestTool _tool = new();

    [Fact]
    public async Task Message_is_answered_stored_and_read_again_without_calling_the_model_on_resend()
    {
        var team = await TeamAsync();
        var id = Guid.CreateVersion7();
        _model.Say("Ela almoçou bem.");

        var reply = await ReadAsync(await SendAsync(team.Caregiver, team.PatientId, "Como foi o almoço?", id));
        var resent = await ReadAsync(await SendAsync(team.Caregiver, team.PatientId, "Como foi o almoço?", id));

        Assert.Equal("assistant", Text(reply, "from"));
        Assert.Equal("Ela almoçou bem.", Text(reply, "text"));
        Assert.Equal(reply.ToJsonString(), resent.ToJsonString());
        Assert.Single(_model.Requests);
        var page = await ConversationAsync(team.Caregiver, team.PatientId);
        Assert.Equal(["Como foi o almoço?", "Ela almoçou bem."], Texts(page));
        Assert.Equal(id, page["messages"]![0]!["id"]!.GetValue<Guid>());
        Assert.Equal("person", Text(page["messages"]![0]!, "from"));
        Assert.Null(page["nextCursor"]);
    }

    [Fact]
    public async Task Request_has_the_fixed_parts_first_and_only_what_is_needed()
    {
        var team = await TeamAsync();

        await ReadAsync(await SendAsync(team.Caregiver, team.PatientId, "Oi"));

        var request = Assert.Single(_model.Requests);
        Assert.Equal("claude-opus-5-6", Text(request, "model"));
        Assert.Equal("medium", Text(request["output_config"]!, "effort"));
        Assert.Equal("default", Text(request, "fallbacks"));
        Assert.Equal("ephemeral", Text(request["cache_control"]!, "type"));
        Assert.Equal("ephemeral", Text(Assert.Single(request["system"]!.AsArray())!["cache_control"]!, "type"));
        Assert.Null(request["thinking"]);
        Assert.Null(request["temperature"]);
        var tool = Assert.Single(request["tools"]!.AsArray())!;
        Assert.True(tool["strict"]!.GetValue<bool>());
        Assert.False(tool["input_schema"]!["additionalProperties"]!.GetValue<bool>());
        Assert.Equal(["user", "system"], Roles(request));
        var context = Text(request["messages"]![1]!, "content");
        Assert.StartsWith("Contexto do app: ", context);
        foreach (var part in new[] { "2030-01-01", "23:00", "terça-feira", "Dona Maria", "Carla", "caregiver" })
        {
            Assert.Contains(part, context);
        }

        var body = request.ToJsonString();
        Assert.DoesNotContain("R. das Flores", body);
        Assert.DoesNotContain("11912345678", body);
        Assert.DoesNotContain("@exemplo.com", body);
    }

    [Fact]
    public async Task C8_7_Conversa_privada_por_pessoa()
    {
        var team = await TeamAsync();
        await ReadAsync(await SendAsync(team.Caregiver, team.PatientId, "segredo do cuidador"));

        Assert.Empty((await ConversationAsync(team.Owner, team.PatientId))["messages"]!.AsArray());
        await ReadAsync(await SendAsync(team.Owner, team.PatientId, "pergunta do responsável"));

        Assert.DoesNotContain("segredo do cuidador", _model.Requests[^1].ToJsonString());
        Assert.Equal(
            ["pergunta do responsável", "Certo."], Texts(await ConversationAsync(team.Owner, team.PatientId)));
        var export = await GetAsync(team.Owner, Route(team.PatientId, "export"));
        Assert.Equal(2, export["conversation"]!.AsArray().Count);
        Assert.DoesNotContain("segredo do cuidador", export.ToJsonString());
    }

    [Fact]
    public async Task Message_id_of_another_conversation_is_refused()
    {
        var team = await TeamAsync();
        var id = Guid.CreateVersion7();
        await ReadAsync(await SendAsync(team.Caregiver, team.PatientId, "minha", id));

        var response = await SendAsync(team.Owner, team.PatientId, "outra", id);

        await AssertErrorAsync(response, HttpStatusCode.Conflict, "id_in_use");
    }

    [Fact]
    public async Task Non_members_and_removed_members_get_not_found_in_the_assistant()
    {
        var team = await TeamAsync();
        var (outsider, _) = await SignUpAsync();
        var (removed, removedId) = await SignUpAsync();
        await AddMemberAsync(removedId, team.PatientId, Role.Caregiver, removedAt: _clock.Now);

        foreach (var client in new[] { outsider, removed })
        {
            await AssertErrorAsync(
                await SendAsync(client, team.PatientId, "Oi"), HttpStatusCode.NotFound, "not_found");
            await AssertErrorAsync(
                await client.GetAsync(Messages(team.PatientId), Cancellation), HttpStatusCode.NotFound, "not_found");
        }

        Assert.Empty(_model.Requests);
    }

    [Fact]
    public async Task C1_6_Sem_consentimento_de_IA()
    {
        var team = await TeamAsync();
        await ReadAsync(await SendAsync(team.Family, team.PatientId, "Oi"));
        await team.Owner.PatchAsJsonAsync(
            Route(team.PatientId, "consent"), new { aiProcessing = false, photos = false }, Cancellation);

        var response = await SendAsync(team.Family, team.PatientId, "Oi de novo");

        await AssertErrorAsync(response, HttpStatusCode.Conflict, "ai_consent_required");
        Assert.Single(_model.Requests);
        // O que existe continua para leitura.
        Assert.Equal(["Oi", "Certo."], Texts(await ConversationAsync(team.Family, team.PatientId)));
    }

    [Theory]
    [InlineData("00000000-0000-0000-0000-000000000000", "Oi")]
    [InlineData("0192f000-0000-7000-8000-000000000001", "")]
    [InlineData("0192f000-0000-7000-8000-000000000001", null)]
    public async Task Invalid_message_is_refused(string id, string? text)
    {
        var team = await TeamAsync();

        var response = await SendAsync(team.Owner, team.PatientId, text!, Guid.Parse(id));

        await AssertErrorAsync(response, HttpStatusCode.BadRequest, "validation");
        Assert.Empty(_model.Requests);
    }

    [Fact]
    public async Task Text_above_4000_characters_is_refused()
    {
        var team = await TeamAsync();

        var response = await SendAsync(team.Owner, team.PatientId, new string('a', 4001));

        await AssertErrorAsync(response, HttpStatusCode.BadRequest, "validation");
    }

    [Fact]
    public async Task Daily_limit_counts_each_person_and_is_released_after_a_day()
    {
        var team = await TeamAsync();
        for (var message = 0; message < 5; message++)
        {
            await ReadAsync(await SendAsync(team.Owner, team.PatientId, "Oi"));
        }

        await AssertErrorAsync(
            await SendAsync(team.Owner, team.PatientId, "Oi"), HttpStatusCode.TooManyRequests, "rate_limited");
        await ReadAsync(await SendAsync(team.Family, team.PatientId, "Oi"));
        await UsingDatabaseAsync(database => database.AssistantTurns.ExecuteUpdateAsync(
            set => set.SetProperty(turn => turn.StartedAt, _clock.Now.AddDays(-1)), Cancellation));
        await ReadAsync(await SendAsync(team.Owner, team.PatientId, "Oi"));
    }

    [Fact]
    public async Task Messages_are_paged_from_the_newest()
    {
        var team = await TeamAsync();
        foreach (var text in new[] { "um", "dois" })
        {
            await ReadAsync(await SendAsync(team.Owner, team.PatientId, text));
        }

        var newest = await GetAsync(team.Owner, $"{Messages(team.PatientId)}?limit=2");
        var older = await GetAsync(
            team.Owner, $"{Messages(team.PatientId)}?limit=2&before={newest["nextCursor"]}");

        Assert.Equal(["dois", "Certo."], Texts(newest));
        Assert.Equal(["um", "Certo."], Texts(older));
        Assert.Null(older["nextCursor"]);
    }

    [Fact]
    public async Task C9_4_Conversa_expira_em_12_meses()
    {
        var team = await TeamAsync();
        await ReadAsync(await SendAsync(team.Owner, team.PatientId, "antiga"));

        _clock.Now = _clock.Now.AddYears(1);
        await RunJobsAsync();
        await UsingDatabaseAsync(async database =>
            Assert.Equal(3, await database.AssistantMessages.CountAsync(Cancellation)));
        _clock.Now = _clock.Now.AddMinutes(1);
        await RunJobsAsync();

        await UsingDatabaseAsync(async database =>
        {
            Assert.Empty(await database.AssistantMessages.ToListAsync(Cancellation));
            Assert.Empty(await database.AssistantTurns.ToListAsync(Cancellation));
            Assert.Empty(await database.Conversations.ToListAsync(Cancellation));
        });
    }

    [Fact]
    public async Task Without_a_key_the_real_model_is_unavailable()
    {
        var model = new ClaudeModel(Options.Create(new AiOptions()));

        var error = await Assert.ThrowsAsync<ApiError>(() => model.CreateAsync(null!, Cancellation));

        Assert.Equal("ai_unavailable", error.Code);
    }

    private static string Messages(Guid patientId) => Route(patientId, "assistant/messages");

    private static Task<HttpResponseMessage> SendAsync(
        HttpClient client, Guid patientId, string text, Guid? id = null) =>
        client.PostAsJsonAsync(Messages(patientId), new { id = id ?? Guid.CreateVersion7(), text }, Cancellation);

    private static Task<JsonNode> ConversationAsync(HttpClient client, Guid patientId) =>
        GetAsync(client, Messages(patientId));

    private static string[] Texts(JsonNode page) =>
        [.. page["messages"]!.AsArray().Select(message => Text(message!, "text"))];

    private static string[] Roles(JsonNode request) =>
        [.. request["messages"]!.AsArray().Select(message => Text(message!, "role"))];
}
