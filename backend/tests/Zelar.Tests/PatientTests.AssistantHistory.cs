using System.Net;
using Microsoft.EntityFrameworkCore;

namespace Zelar.Tests;

/// <summary>O histórico que volta ao modelo, os segmentos e um turno de cada vez.</summary>
public sealed partial class PatientTests
{
    [Fact]
    public async Task Historico_volta_ao_modelo_exatamente_como_estava()
    {
        var team = await TeamAsync();
        object thinking = new { type = "thinking", thinking = "é", signature = "abc+/=" };
        _model.Stop("tool_use", [thinking, .. FakeAssistantModel.ToolUses("almoço")]);
        _model.Stop("end_turn", thinking, FakeAssistantModel.Text("Bem."));

        await ReadAsync(await SendAsync(team.Owner, team.PatientId, "Como foi?"));
        _clock.Now = _clock.Now.AddMinutes(5);
        await ReadAsync(await SendAsync(team.Owner, team.PatientId, "E o jantar?"));

        var before = _model.Requests[1]["messages"]!.AsArray();
        var after = _model.Requests[2]["messages"]!.AsArray();
        Assert.Equal(
            before.Select(message => message!.ToJsonString()),
            after.Take(before.Count).Select(message => message!.ToJsonString()));
        Assert.Equal(["thinking", "text"], after[before.Count]!["content"]!.AsArray()
            .Select(block => Text(block!, "type")));
        Assert.Equal("abc+/=", Text(after[before.Count]!["content"]![0]!, "signature"));
    }

    [Theory]
    [InlineData("day")]
    [InlineData("roles")]
    [InlineData("tokens")]
    public async Task Segmento_novo_comeca_com_as_mensagens_recentes_como_texto(string reason)
    {
        var team = await TeamAsync();
        _model.Then(FakeAssistantModel.Response(
            "end_turn", reason == "tokens" ? 60_001 : 10, FakeAssistantModel.Text("Primeira resposta.")));
        await ReadAsync(await SendAsync(team.Caregiver, team.PatientId, "primeira pergunta"));
        if (reason == "day")
        {
            // Passa da meia-noite no fuso do paciente.
            _clock.Now = _clock.Now.AddHours(1);
            await SignInAsync(team.Caregiver, _accounts.Single(account => account.Client == team.Caregiver).Email);
        }

        if (reason == "roles")
        {
            await UsingDatabaseAsync(database => database.Database.ExecuteSqlAsync(
                $"""UPDATE "Memberships" SET "Roles" = ARRAY['Family'] WHERE "UserId" = {team.CaregiverId}""",
                Cancellation));
        }

        await ReadAsync(await SendAsync(team.Caregiver, team.PatientId, "segunda pergunta"));

        var request = _model.Requests[1];
        Assert.Equal(["user", "system"], Roles(request));
        var blocks = request["messages"]![0]!["content"]!.AsArray();
        Assert.StartsWith("Histórico recente", Text(blocks[0]!, "text"));
        Assert.Contains("primeira pergunta", Text(blocks[0]!, "text"));
        Assert.Equal("segunda pergunta", Text(blocks[1]!, "text"));
        Assert.Equal(4, (await ConversationAsync(team.Caregiver, team.PatientId))["messages"]!.AsArray().Count);
    }

    [Fact]
    public async Task Turno_recusado_fica_fora_das_recentes_de_um_segmento_novo()
    {
        var team = await TeamAsync();
        await ReadAsync(await SendAsync(team.Owner, team.PatientId, "antes"));
        _model.Stop("refusal");
        await ReadAsync(await SendAsync(team.Owner, team.PatientId, "pedido recusado"));
        _clock.Now = _clock.Now.AddHours(1);
        await SignInAsync(team.Owner, _accounts.Single(account => account.Client == team.Owner).Email);

        await ReadAsync(await SendAsync(team.Owner, team.PatientId, "Oi"));

        var history = Text(_model.Requests[^1]["messages"]![0]!["content"]![0]!, "text");
        Assert.Contains("antes", history);
        Assert.DoesNotContain("pedido recusado", history);
        Assert.DoesNotContain("Não posso ajudar", history);
    }

    [Fact]
    public async Task Contexto_cheio_repete_uma_vez_em_segmento_novo()
    {
        var team = await TeamAsync();
        await ReadAsync(await SendAsync(team.Owner, team.PatientId, "antes"));
        _model.Stop("model_context_window_exceeded");
        _model.Say("Agora coube.");

        var reply = await ReadAsync(await SendAsync(team.Owner, team.PatientId, "depois"));

        Assert.Equal("Agora coube.", Text(reply, "text"));
        Assert.Equal(["user", "system", "assistant", "user", "system"], Roles(_model.Requests[1]));
        Assert.Equal(["user", "system"], Roles(_model.Requests[2]));
        Assert.Contains("antes", _model.Requests[2].ToJsonString());
    }

    [Fact]
    public async Task Um_turno_por_vez_em_cada_conversa()
    {
        var team = await TeamAsync();
        var id = Guid.CreateVersion7();
        var held = _model.Hold();
        var first = SendAsync(team.Owner, team.PatientId, "primeira", id);
        await WaitForModelAsync(first);

        await AssertErrorAsync(
            await SendAsync(team.Owner, team.PatientId, "segunda"), HttpStatusCode.Conflict, "assistant_busy");
        await AssertErrorAsync(
            await SendAsync(team.Owner, team.PatientId, "primeira", id), HttpStatusCode.Conflict, "assistant_busy");
        await ReadAsync(await SendAsync(team.Family, team.PatientId, "outra conversa"));
        held.SetResult(FakeAssistantModel.Response("end_turn", FakeAssistantModel.Text("Pronto.")));

        Assert.Equal("Pronto.", Text(await ReadAsync(await first), "text"));
    }

    [Fact]
    public async Task Turno_preso_por_3_minutos_e_liberado_e_descartado()
    {
        var team = await TeamAsync();
        var held = _model.Hold();
        var first = SendAsync(team.Owner, team.PatientId, "presa");
        await WaitForModelAsync(first);
        _clock.Now = _clock.Now.AddMinutes(3).AddSeconds(1);

        await ReadAsync(await SendAsync(team.Owner, team.PatientId, "seguinte"));
        held.SetResult(FakeAssistantModel.Response("end_turn", FakeAssistantModel.Text("Atrasada.")));

        await AssertErrorAsync(await first, HttpStatusCode.ServiceUnavailable, "ai_unavailable");
        Assert.Equal(["seguinte", "Certo."], Texts(await ConversationAsync(team.Owner, team.PatientId)));
    }

    private async Task WaitForModelAsync(Task request)
    {
        while (_model.Requests.Count == 0 && !request.IsCompleted)
        {
            await Task.Delay(10, Cancellation);
        }
    }
}
