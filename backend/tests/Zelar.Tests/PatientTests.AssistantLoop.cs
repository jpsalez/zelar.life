using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using Anthropic.Exceptions;
using Microsoft.EntityFrameworkCore;
using Zelar.Api.Common;
using Zelar.Api.Modules.Assistant;

namespace Zelar.Tests;

/// <summary>O laço de ferramentas e o que acontece quando o modelo falha.</summary>
public sealed partial class PatientTests
{
    [Fact]
    public async Task Tool_results_go_back_in_a_single_message()
    {
        var team = await TeamAsync();
        _tool.Run = call => call.Position == 0 ? new("feito") : throw new ApiError(409, "x", "Já registrado.");
        _model.UseTool("almoço", "jantar");
        _model.Say("Pronto.");
        var id = Guid.CreateVersion7();

        var reply = await ReadAsync(await SendAsync(team.Caregiver, team.PatientId, "Como foi?", id));

        Assert.Equal("Pronto.", Text(reply, "text"));
        Assert.Equal(
            [(team.PatientId, team.CaregiverId, id, 0), (team.PatientId, team.CaregiverId, id, 1)],
            _tool.Calls.Select(call => (call.PatientId, call.UserId, call.MessageId, call.Position)));
        Assert.Equal("jantar", _tool.Calls[1].Input["topic"].GetString());
        Assert.Equal(["user", "system", "assistant", "user"], Roles(_model.Requests[1]));
        var results = _model.Requests[1]["messages"]![3]!["content"]!.AsArray();
        Assert.Equal(["toolu_0", "toolu_1"], results.Select(result => Text(result!, "tool_use_id")));
        Assert.Equal([false, true], results.Select(result => result!["is_error"]!.GetValue<bool>()));
        Assert.Equal("Já registrado.", Text(results[1]!, "content"));
    }

    [Fact]
    public async Task Unexpected_tool_failure_is_an_error_result_without_details()
    {
        var team = await TeamAsync();
        _tool.Run = _ => throw new InvalidOperationException("segredo");
        _model.UseTool("almoço");

        await ReadAsync(await SendAsync(team.Owner, team.PatientId, "Como foi?"));

        Assert.True(_model.Requests[1]["messages"]![3]!["content"]![0]!["is_error"]!.GetValue<bool>());
        Assert.DoesNotContain("segredo", _model.Requests[1].ToJsonString());
    }

    [Fact]
    public async Task Closing_tool_ends_the_turn_and_keeps_the_history_valid()
    {
        var team = await TeamAsync();
        _tool.Run = _ => new("perguntado") { Closing = "Qual remédio?" };
        _model.UseTool("um", "dois");

        var reply = await ReadAsync(await SendAsync(team.Owner, team.PatientId, "Dei o remédio"));
        await ReadAsync(await SendAsync(team.Owner, team.PatientId, "A losartana"));

        Assert.Equal("Qual remédio?", Text(reply, "text"));
        Assert.Single(_tool.Calls);
        Assert.Equal(2, _model.Requests.Count);
        Assert.Equal(
            ["user", "system", "assistant", "user", "assistant", "user", "system"], Roles(_model.Requests[1]));
    }

    [Fact]
    public async Task Turn_stops_at_8_model_calls()
    {
        var team = await TeamAsync();
        for (var call = 0; call < 9; call++)
        {
            _model.UseTool("de novo");
        }

        var response = await SendAsync(team.Owner, team.PatientId, "Oi");

        await AssertErrorAsync(response, HttpStatusCode.ServiceUnavailable, "ai_unavailable");
        Assert.Equal(8, _model.Requests.Count);
        Assert.Equal(7, _tool.Calls.Count);
    }

    [Fact]
    public async Task Refusal_shows_a_fixed_text_and_stays_out_of_the_model_history()
    {
        var team = await TeamAsync();
        var id = Guid.CreateVersion7();
        _model.Stop("refusal", FakeAssistantModel.ToolUses("proibido"));

        var reply = await ReadAsync(await SendAsync(team.Owner, team.PatientId, "pedido recusado", id));
        await ReadAsync(await SendAsync(team.Owner, team.PatientId, "Oi"));

        Assert.StartsWith("Não posso ajudar com isso.", Text(reply, "text"));
        Assert.Empty(_tool.Calls);
        Assert.Equal(["user", "system"], Roles(_model.Requests[1]));
        Assert.DoesNotContain("pedido recusado", _model.Requests[1]["messages"]![1]!.ToJsonString());
        Assert.Contains("pedido recusado", Texts(await ConversationAsync(team.Owner, team.PatientId)));
    }

    [Theory]
    [InlineData("max_tokens")]
    [InlineData("pause_turn")]
    public async Task Cut_response_saves_nothing_and_runs_no_tool(string stopReason)
    {
        var team = await TeamAsync();
        _model.Stop(stopReason, FakeAssistantModel.ToolUses("cortado"));

        var response = await SendAsync(team.Owner, team.PatientId, "Oi");

        await AssertErrorAsync(response, HttpStatusCode.ServiceUnavailable, "ai_unavailable");
        Assert.Empty(_tool.Calls);
        Assert.Empty((await ConversationAsync(team.Owner, team.PatientId))["messages"]!.AsArray());
    }

    [Theory]
    [InlineData(1, HttpStatusCode.OK)]
    [InlineData(2, HttpStatusCode.ServiceUnavailable)]
    public async Task Schema_failure_is_retried_once(int failures, HttpStatusCode expected)
    {
        var team = await TeamAsync();
        for (var failure = 0; failure < failures; failure++)
        {
            _model.Stop("schema_enforcement_failed", FakeAssistantModel.ToolUses("descartado"));
        }

        var response = await SendAsync(team.Owner, team.PatientId, "Oi");

        Assert.Equal(expected, response.StatusCode);
        Assert.Equal(2, _model.Requests.Count);
        Assert.Empty(_tool.Calls);
    }

    [Fact]
    public async Task C8_8_IA_fora_nao_afeta_registro()
    {
        var team = await TeamAsync();
        var id = Guid.CreateVersion7();
        _model.Fail(new AnthropicIOException("sem rede", new HttpRequestException()));
        _model.Fail(new TaskCanceledException());

        foreach (var _ in new[] { "rede", "tempo" })
        {
            await AssertErrorAsync(
                await SendAsync(team.Caregiver, team.PatientId, "Oi", id),
                HttpStatusCode.ServiceUnavailable, "ai_unavailable");
        }

        var record = await PostRecordAsync(team.Caregiver, team.PatientId, NewRecord());
        Assert.Equal(HttpStatusCode.Created, record.StatusCode);
        // O reenvio depois da falha é uma nova tentativa.
        await ReadAsync(await SendAsync(team.Caregiver, team.PatientId, "Oi", id));
        await UsingDatabaseAsync(async database =>
        {
            var turn = await database.AssistantTurns.SingleAsync(Cancellation);
            Assert.Equal((TurnStatus.Done, 3), (turn.Status, turn.Attempts));
        });
    }

    [Fact]
    public async Task Failure_after_a_write_answers_with_what_was_saved_and_closes_the_history()
    {
        var team = await TeamAsync();
        var id = Guid.CreateVersion7();
        _tool.Run = _ => new("gravado") { Saved = new("record", "Almoço", "Comeu tudo") };
        _model.UseTool("almoço");
        _model.Fail(new AnthropicIOException("sem rede", new HttpRequestException()));

        var reply = await ReadAsync(await SendAsync(team.Owner, team.PatientId, "Ela almoçou", id));
        var resent = await ReadAsync(await SendAsync(team.Owner, team.PatientId, "Ela almoçou", id));

        Assert.Equal("Gravei, mas não consegui terminar a resposta.", Text(reply, "text"));
        var saved = Assert.Single(reply["saved"]!.AsArray())!;
        Assert.Equal(("record", "Almoço"), (Text(saved, "kind"), Text(saved, "title")));
        Assert.Null(saved["mark"]);
        Assert.Equal(reply.ToJsonString(), resent.ToJsonString());
        Assert.Single(_tool.Calls);
        await ReadAsync(await SendAsync(team.Owner, team.PatientId, "Obrigado"));
        Assert.Equal(
            ["user", "system", "assistant", "user", "assistant", "user", "system"], Roles(_model.Requests[^1]));

    }

    [Fact]
    public async Task Deadline_during_a_tool_still_shows_what_was_saved()
    {
        var team = await TeamAsync();
        _tool.Run = call =>
        {
            if (call.Position > 0)
            {
                _clock.ExpireLastTimer();
            }

            return new("gravado") { Saved = new("record", "Almoço", "Comeu tudo") };
        };
        _model.UseTool("almoço", "jantar");

        var reply = await ReadAsync(await SendAsync(team.Owner, team.PatientId, "Ela comeu"));

        Assert.Equal("Gravei, mas não consegui terminar a resposta.", Text(reply, "text"));
        Assert.Single(reply["saved"]!.AsArray());
        Assert.Single(_model.Requests);
    }

    [Theory]
    [InlineData("consent", HttpStatusCode.Conflict, "ai_consent_required")]
    [InlineData("access", HttpStatusCode.NotFound, "not_found")]
    public async Task Consent_or_access_withdrawn_mid_turn_stops_the_calls(
        string withdrawn, HttpStatusCode status, string code)
    {
        var team = await TeamAsync();
        var held = _model.Hold();
        var request = SendAsync(team.Caregiver, team.PatientId, "Como foi?");
        await WaitForModelAsync(request);
        if (withdrawn == "consent")
        {
            await ReadAsync(await team.Owner.PatchAsJsonAsync(
                Route(team.PatientId, "consent"), new { aiProcessing = false, photos = false }, Cancellation));
        }
        else
        {
            await team.Owner.DeleteAsync(Route(team.PatientId, $"members/{team.CaregiverId}"), Cancellation);
        }

        held.SetResult(FakeAssistantModel.Response("tool_use", FakeAssistantModel.ToolUses("almoço")));

        await AssertErrorAsync(await request, status, code);
        Assert.Single(_model.Requests);
    }
}
