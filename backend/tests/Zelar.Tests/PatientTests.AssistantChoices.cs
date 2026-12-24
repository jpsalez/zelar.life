using System.Net;

namespace Zelar.Tests;

/// <summary>A pergunta com opções e a escolha da pessoa.</summary>
public sealed partial class PatientTests
{
    [Fact]
    public async Task Pergunta_com_opcoes_vai_no_historico_de_um_segmento_novo()
    {
        var team = await TeamAsync();
        _model.Call("ask_choice", new { question = "Qual remédio?", options = new[] { "Losartana", "AAS" } });
        var asked = await ReadAsync(await SendAsync(team.Owner, team.PatientId, "Dei o remédio"));
        _clock.Now = _clock.Now.AddHours(1);
        await SignInAsync(team.Owner, _accounts.Single(account => account.Client == team.Owner).Email);

        await ReadAsync(await AnswerChoiceAsync(team.Owner, team.PatientId, "AAS", Id(asked)));

        var history = Text(_model.Requests[^1]["messages"]![0]!["content"]![0]!, "text");
        Assert.Contains("Qual remédio?", history);
        Assert.Contains("""["Losartana","AAS"]""", history);
    }

    [Fact]
    public async Task Pergunta_com_opcoes_fica_marcada_com_a_primeira_escolha()
    {
        var team = await TeamAsync();
        _model.Call("ask_choice", new { question = "Qual remédio?", options = new[] { "Losartana", "AAS" } });
        var asked = await ReadAsync(await SendAsync(team.Owner, team.PatientId, "Dei o remédio"));

        await ReadAsync(await AnswerChoiceAsync(team.Owner, team.PatientId, "AAS", Id(asked)));
        await ReadAsync(await AnswerChoiceAsync(team.Owner, team.PatientId, "Losartana", Id(asked)));

        Assert.Equal(("choice", "Qual remédio?"), (Text(asked, "kind"), Text(asked, "question")));
        Assert.Equal("""["Losartana","AAS"]""", asked["options"]!.ToJsonString());
        Assert.Null(asked["resolved"]);
        var page = await ConversationAsync(team.Owner, team.PatientId);
        Assert.Equal("AAS", Text(page["messages"]![1]!, "resolved"));
    }

    [Fact]
    public async Task Escolha_de_pergunta_alheia_ou_de_resposta_comum_e_recusada()
    {
        var team = await TeamAsync();
        _model.Call("ask_choice", new { question = "Qual?", options = new[] { "um", "dois" } });
        var asked = await ReadAsync(await SendAsync(team.Owner, team.PatientId, "Dei"));
        var plain = await ReadAsync(await SendAsync(team.Owner, team.PatientId, "Oi"));

        await AssertErrorAsync(
            await AnswerChoiceAsync(team.Family, team.PatientId, "um", Id(asked)),
            HttpStatusCode.BadRequest, "validation");
        await AssertErrorAsync(
            await AnswerChoiceAsync(team.Owner, team.PatientId, "um", Id(plain)),
            HttpStatusCode.BadRequest, "validation");
    }

    private static Task<HttpResponseMessage> AnswerChoiceAsync(
        HttpClient client, Guid patientId, string text, Guid choiceOf) =>
        client.PostAsJsonAsync(
            Messages(patientId), new { id = Guid.CreateVersion7(), text, choiceOf }, Cancellation);
}
