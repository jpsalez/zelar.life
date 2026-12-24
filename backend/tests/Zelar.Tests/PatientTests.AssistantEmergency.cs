using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Zelar.Api.Modules.Team;

namespace Zelar.Tests;

/// <summary>Termos graves na conversa: a emergência abre por regra, com ou sem a IA (contrato 7.1).</summary>
public sealed partial class PatientTests
{
    private const string Fall = "Ela teve uma queda no banheiro";

    [Fact]
    public async Task C7_1_Termo_grave_sem_IA()
    {
        var team = await TeamAsync();
        var id = Guid.CreateVersion7();
        _model.Fail(new InvalidOperationException("segredo"));

        var reply = await ReadAsync(await SendAsync(team.Caregiver, team.PatientId, Fall, id));

        Assert.Equal(id, reply["emergency"]!["id"]!.GetValue<Guid>());
        Assert.Equal("assistant", Text(reply, "from"));
        Assert.Contains("Ligue 192", Text(reply, "text"));
        var emergency = await GetAsync(team.Owner, Route(team.PatientId, "emergencies/active"));
        Assert.Equal("assistant", Text(emergency, "source"));
        Assert.Equal("Aviso pelo assistente", Text(emergency, "reason"));
        Assert.Equal("Carla", Text(emergency, "triggeredBy"));
        var notice = Assert.Single(await InboxAsync(team.Owner), item => Text(item, "kind") == "emergency");
        Assert.DoesNotContain("banheiro", notice.ToJsonString());
    }

    [Fact]
    public async Task C7_1_Resposta_do_modelo_vem_depois_do_texto_fixo_e_o_reenvio_nao_duplica()
    {
        var team = await TeamAsync();
        var id = Guid.CreateVersion7();
        _model.Say("Fique com ela.");

        var reply = await ReadAsync(await SendAsync(team.Caregiver, team.PatientId, Fall, id));
        var resent = await ReadAsync(await SendAsync(team.Caregiver, team.PatientId, Fall, id));

        Assert.StartsWith("Abri uma emergência", Text(reply, "text"));
        Assert.EndsWith("Fique com ela.", Text(reply, "text"));
        Assert.Equal(reply.ToJsonString(), resent.ToJsonString());
        Assert.Single(_model.Requests);
        var page = await ConversationAsync(team.Caregiver, team.PatientId);
        Assert.Equal(id, page["messages"]![1]!["emergency"]!["id"]!.GetValue<Guid>());
        await AssertEmergenciesAsync(1, notices: 2);
    }

    [Fact]
    public async Task C7_1_Reenvio_depois_da_falha_nao_cria_outra()
    {
        var team = await TeamAsync();
        var id = Guid.CreateVersion7();
        _model.Fail(new InvalidOperationException("segredo"));

        await ReadAsync(await SendAsync(team.Caregiver, team.PatientId, Fall, id));
        var reply = await ReadAsync(await SendAsync(team.Caregiver, team.PatientId, Fall, id));

        Assert.Equal(id, reply["emergency"]!["id"]!.GetValue<Guid>());
        await AssertEmergenciesAsync(1, notices: 2);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task C7_1_Sem_consentimento_a_emergencia_abre_e_nada_vai_ao_modelo(bool revokeAll)
    {
        var team = await TeamAsync();
        await (revokeAll
            ? team.Owner.PostAsync(Route(team.PatientId, "consent/revoke"), null, Cancellation)
            : team.Owner.PatchAsJsonAsync(
                Route(team.PatientId, "consent"), new { aiProcessing = false, photos = false }, Cancellation));

        var reply = await ReadAsync(await SendAsync(team.Family, team.PatientId, "caiu"));

        Assert.NotNull(reply["emergency"]);
        Assert.Empty(_model.Requests);
        Assert.Empty((await ConversationAsync(team.Family, team.PatientId))["messages"]!.AsArray());
        await AssertEmergenciesAsync(1, notices: 1);
    }

    [Fact]
    public async Task C7_1_Termo_grave_vale_com_o_assistente_ocupado_e_com_o_limite_estourado()
    {
        var team = await TeamAsync();
        for (var message = 0; message < 4; message++)
        {
            await ReadAsync(await SendAsync(team.Owner, team.PatientId, "Oi"));
        }

        var held = _model.Hold();
        var waiting = SendAsync(team.Owner, team.PatientId, "Oi");
        await UntilAsync(() => _model.Requests.Count == 5);

        var busy = await ReadAsync(await SendAsync(team.Owner, team.PatientId, "desmaiou"));
        held.SetResult(FakeAssistantModel.Response("end_turn", FakeAssistantModel.Text("Certo.")));
        await ReadAsync(await waiting);
        var limited = await ReadAsync(await SendAsync(team.Owner, team.PatientId, "dor no peito"));

        Assert.Equal(busy["emergency"]!.ToJsonString(), limited["emergency"]!.ToJsonString());
        Assert.Equal(5, _model.Requests.Count);
    }

    [Fact]
    public async Task C7_1_Termo_grave_vale_na_recusa_do_modelo()
    {
        var team = await TeamAsync();
        _model.Stop("refusal");

        var reply = await ReadAsync(await SendAsync(team.Owner, team.PatientId, "falta de ar"));

        Assert.NotNull(reply["emergency"]);
        Assert.Contains("Ligue 192", Text(reply, "text"));
    }

    /// <summary>Com outra aberta, o disparo se junta a ela e a resposta aponta a aberta (07, regra 4.1.5).</summary>
    [Fact]
    public async Task C7_1_Com_emergencia_aberta_a_resposta_leva_a_ativa()
    {
        var team = await TeamAsync();
        var active = await ReadAsync(await TriggerAsync(team.Family, team.PatientId, NewEmergency()));

        var reply = await ReadAsync(await SendAsync(team.Caregiver, team.PatientId, Fall));

        Assert.Equal(Text(active, "id"), Text(reply["emergency"]!, "id"));
        Assert.StartsWith("Já há uma emergência aberta: toquei o alarme de novo.", Text(reply, "text"));
        Assert.DoesNotContain("Foi engano", Text(reply, "text"));
        var current = await GetAsync(team.Owner, Route(team.PatientId, "emergencies/active"));
        Assert.Equal(Text(active, "id"), Text(current, "id"));
    }

    [Theory]
    [InlineData("button")]
    [InlineData("assistant")]
    [InlineData("joined")]
    public async Task C7_1_Quem_ja_pediu_ajuda_nao_toca_de_novo(string first)
    {
        var team = await TeamAsync();
        if (first == "joined")
        {
            await ReadAsync(await TriggerAsync(team.Family, team.PatientId, NewEmergency()));
        }

        var asked = first == "button"
            ? Text(await ReadAsync(await TriggerAsync(team.Caregiver, team.PatientId, NewEmergency())), "id")
            : Text((await ReadAsync(await SendAsync(team.Caregiver, team.PatientId, Fall)))["emergency"]!, "id");
        var rows = await EmergencyRowsAsync();

        var reply = await ReadAsync(await SendAsync(team.Caregiver, team.PatientId, "ela caiu mesmo"));

        Assert.Equal(asked, Text(reply["emergency"]!, "id"));
        Assert.StartsWith("A emergência continua aberta.", Text(reply, "text"));
        Assert.Equal(rows, await EmergencyRowsAsync());
    }

    [Fact]
    public async Task C7_1_Depois_de_encerrada_o_termo_grave_dispara_e_o_reenvio_antigo_nao()
    {
        var team = await TeamAsync();
        var (first, repeated) = (Guid.CreateVersion7(), Guid.CreateVersion7());
        await ReadAsync(await SendAsync(team.Caregiver, team.PatientId, Fall, first));
        await ReadAsync(await SendAsync(team.Caregiver, team.PatientId, Fall, repeated));
        await ReadAsync(await team.Caregiver.PostAsJsonAsync(
            Route(team.PatientId, $"emergencies/{first}/close"), new { outcome = "mistake" }, Cancellation));

        await ReadAsync(await SendAsync(team.Caregiver, team.PatientId, Fall, repeated));
        Assert.Equal(1, await EmergencyRowsAsync());
        var reply = await ReadAsync(await SendAsync(team.Caregiver, team.PatientId, Fall));

        Assert.StartsWith("Abri uma emergência", Text(reply, "text"));
        Assert.NotEqual(first.ToString(), Text(reply["emergency"]!, "id"));
        Assert.Equal(2, await EmergencyRowsAsync());
    }

    [Fact]
    public async Task C7_1_Texto_com_caractere_invalido_abre_a_emergencia()
    {
        var team = await TeamAsync();

        var reply = await ReadAsync(await SendAsync(team.Owner, team.PatientId, "ela caiu \uFFFE"));

        Assert.NotNull(reply["emergency"]);
    }

    [Fact]
    public async Task C1_7_Ex_membro_que_disparou_nao_recebe_a_emergencia_aberta()
    {
        var team = await TeamAsync();
        await ReadAsync(await SendAsync(team.Caregiver, team.PatientId, Fall));
        await ReadAsync(await team.Owner.DeleteAsync(
            Route(team.PatientId, $"members/{team.CaregiverId}"), Cancellation));

        await AssertErrorAsync(
            await SendAsync(team.Caregiver, team.PatientId, Fall), HttpStatusCode.NotFound, "not_found");
    }

    [Fact]
    public async Task C1_7_Nao_membro_com_termo_grave_recebe_404_e_nada_dispara()
    {
        var team = await TeamAsync();
        var (outsider, _) = await SignUpAsync();
        var (removed, removedId) = await SignUpAsync();
        await AddMemberAsync(removedId, team.PatientId, Role.Caregiver, removedAt: _clock.Now);

        foreach (var client in new[] { outsider, removed })
        {
            await AssertErrorAsync(
                await SendAsync(client, team.PatientId, Fall), HttpStatusCode.NotFound, "not_found");
        }

        await AssertEmergenciesAsync(0, notices: 0);
    }

    [Fact]
    public async Task C8_Sem_termo_grave_a_resposta_nao_leva_emergencia()
    {
        var team = await TeamAsync();
        _model.Say("Se ela caiu, ligue.");

        var reply = await ReadAsync(await SendAsync(team.Owner, team.PatientId, "Como foi o dia?"));

        Assert.Null(reply["emergency"]);
        await AssertEmergenciesAsync(0, notices: 0);
    }

    private static async Task UntilAsync(Func<bool> condition)
    {
        while (!condition())
        {
            await Task.Delay(20, Cancellation);
        }
    }

    private async Task<int> EmergencyRowsAsync()
    {
        var rows = 0;
        await UsingDatabaseAsync(async database => rows = await database.Emergencies.CountAsync(Cancellation));
        return rows;
    }

    private Task AssertEmergenciesAsync(int count, int notices) => UsingDatabaseAsync(async database =>
    {
        Assert.Equal(count, await database.Emergencies.CountAsync(Cancellation));
        Assert.Equal(
            notices,
            await database.InboxItems.CountAsync(
                item => item.Kind == Api.Modules.Inbox.InboxKind.Emergency, Cancellation));
    });
}
