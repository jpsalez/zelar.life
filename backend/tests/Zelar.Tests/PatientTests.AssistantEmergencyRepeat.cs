using System.Net.Http.Json;

namespace Zelar.Tests;

/// <summary>O que cala ou não o alarme: a fala repetida, a opção tocada e o reenvio depois de encerrada.</summary>
public sealed partial class PatientTests
{
    [Fact]
    public async Task C7_1_Aberta_esquecida_volta_a_tocar_depois_de_10_minutos()
    {
        var team = await TeamAsync();
        await ReadAsync(await SendAsync(team.Caregiver, team.PatientId, Fall));

        foreach (var (minutes, rows) in new[] { (9, 1), (1, 2), (9, 2), (1, 3) })
        {
            _clock.Now = _clock.Now.AddMinutes(minutes);
            await SignInAsync(team.Caregiver, _accounts.Single(account => account.Client == team.Caregiver).Email);

            var reply = await ReadAsync(await SendAsync(team.Caregiver, team.PatientId, "ela não respira"));

            Assert.NotNull(reply["emergency"]);
            Assert.Equal(rows, await EmergencyRowsAsync());
        }
    }

    [Theory]
    [InlineData("Queda")]
    [InlineData("Ela caiu agora")]
    public async Task C7_1_Opcao_do_modelo_passa_pela_regra(string option)
    {
        var team = await TeamAsync();
        _model.Call("ask_choice", new { question = "O que houve?", options = new[] { option, "Outro" } });
        var asked = await ReadAsync(await SendAsync(team.Owner, team.PatientId, "ela não está bem"));

        var reply = await ReadAsync(await AnswerChoiceAsync(team.Owner, team.PatientId, option, Id(asked)));

        Assert.NotNull(reply["emergency"]);
        Assert.Equal(1, await EmergencyRowsAsync());
    }

    [Fact]
    public async Task C7_1_Opcao_com_a_emergencia_encerrada_abre_outra()
    {
        var team = await TeamAsync();
        _model.Call("ask_choice", new { question = "O que houve?", options = new[] { "Queda", "Outro" } });
        var asked = await ReadAsync(await SendAsync(team.Owner, team.PatientId, Fall));
        await CloseEmergencyAsync(team.Owner, team.PatientId, Text(asked["emergency"]!, "id"));

        var reply = await ReadAsync(await AnswerChoiceAsync(team.Owner, team.PatientId, "Queda", Id(asked)));

        Assert.NotEqual(Text(asked["emergency"]!, "id"), Text(reply["emergency"]!, "id"));
        Assert.Equal(2, await EmergencyRowsAsync());
    }

    [Theory]
    [InlineData(5, 1)]
    [InlineData(11, 2)]
    public async Task C7_1_Opcao_com_a_emergencia_aberta_vale_como_fala(int minutes, int rows)
    {
        var team = await TeamAsync();
        _model.Call("ask_choice", new { question = "Como ela está?", options = new[] { "Está sem respirar", "Bem" } });
        var asked = await ReadAsync(await SendAsync(team.Owner, team.PatientId, Fall));
        _clock.Now = _clock.Now.AddMinutes(minutes);
        await SignInAsync(team.Owner, _accounts.Single(account => account.Client == team.Owner).Email);

        var reply = await ReadAsync(
            await AnswerChoiceAsync(team.Owner, team.PatientId, "Está sem respirar", Id(asked)));

        Assert.Equal(Text(asked["emergency"]!, "id"), Text(reply["emergency"]!, "id"));
        Assert.Equal(rows, await EmergencyRowsAsync());
    }

    [Fact]
    public async Task C7_1_Reenvio_de_falha_ja_encerrada_nao_diz_que_abriu()
    {
        var team = await TeamAsync();
        var id = Guid.CreateVersion7();
        _model.Fail(new InvalidOperationException("segredo"));
        await ReadAsync(await SendAsync(team.Caregiver, team.PatientId, Fall, id));
        await CloseEmergencyAsync(team.Caregiver, team.PatientId, id.ToString());

        var reply = await ReadAsync(await SendAsync(team.Caregiver, team.PatientId, Fall, id));

        Assert.StartsWith("A emergência desta mensagem já foi encerrada e não abri outra.", Text(reply, "text"));
        Assert.Equal(1, await EmergencyRowsAsync());
    }

    private static async Task CloseEmergencyAsync(HttpClient client, Guid patientId, string id) =>
        await ReadAsync(await client.PostAsJsonAsync(
            Route(patientId, $"emergencies/{id}/close"), new { outcome = "mistake" }, Cancellation));
}
