using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Zelar.Api.Common;
using Zelar.Api.Jobs;
using Zelar.Api.Modules.Inbox;

namespace Zelar.Tests;

/// <summary>Push: nova tentativa, corridas e a emergência.</summary>
public sealed partial class PatientTests
{
    [Fact]
    public async Task Falha_e_reenviada_com_espera_crescente_ate_cinco()
    {
        await QueuedQuestionAsync();
        _push.Answer = _ => throw new HttpRequestException("segredo");

        foreach (var wait in (int[])[0, 30, 120, 480, 1920, 100_000])
        {
            _clock.Now = _clock.Now.AddSeconds(wait - 1);
            await SendPushAsync();
            _clock.Now = _clock.Now.AddSeconds(1);
            await SendPushAsync();
        }

        Assert.Equal(5, _push.Messages.Count);
        var delivery = await DeliveryAsync();
        Assert.Equal(
            (DeliveryStatus.Failed, 5, "HttpRequestException"), (delivery.Status, delivery.Attempts, delivery.Error));
    }

    [Fact]
    public async Task Token_invalido_revoga_o_aparelho()
    {
        var team = await QueuedQuestionAsync();
        _push.Answer = _ => Task.FromResult(PushResult.InvalidToken);

        await SendPushAsync();
        await AskAsync(team.Caregiver, team.PatientId);
        await SendPushAsync();

        Assert.Single(_push.Messages);
        await UsingDatabaseAsync(async database =>
            Assert.NotNull((await database.Devices.SingleAsync(Cancellation)).RevokedAt));
        await RegisterAsync(team.Owner, "celular");
        await UsingDatabaseAsync(async database =>
            Assert.Null((await database.Devices.SingleAsync(Cancellation)).RevokedAt));
    }

    [Fact]
    public async Task Duas_instancias_ao_mesmo_tempo_nao_repetem()
    {
        await QueuedQuestionAsync();
        _push.Answer = async _ =>
        {
            await Task.Delay(100, Cancellation);
            return PushResult.Sent;
        };

        await Task.WhenAll(SendPushAsync(), SendPushAsync(), SendPushAsync());

        Assert.Single(_push.Messages);
        Assert.Equal(DeliveryStatus.Sent, (await DeliveryAsync()).Status);
    }

    [Fact]
    public async Task C7_Emergencia_sai_primeiro_com_alarme_e_acorda_o_envio()
    {
        var team = await QueuedQuestionAsync();
        var bell = _api.Services.GetRequiredService<DeliveryBell>();

        await ReadAsync(await TriggerAsync(team.Caregiver, team.PatientId, NewEmergency()));
        var rang = await bell.WaitAsync(TimeSpan.Zero, Cancellation);
        await SendPushAsync();

        Assert.True(rang);
        Assert.Equal(
            [("Emergência: Dona Maria", true), ("Nova dúvida: Dona Maria", false)],
            _push.Messages.Select(message => (message.Title!, message.Alarm)));
    }

    [Fact]
    public async Task C7_2_Primeira_resposta_cala_o_alarme_e_o_encerramento_e_avisado()
    {
        var team = await TeamAsync();
        await RegisterAsync(team.Owner, "responsavel");
        await RegisterAsync(team.Family, "familiar");
        var id = Id(await ReadAsync(await TriggerAsync(team.Caregiver, team.PatientId, NewEmergency())));
        await SendPushAsync();
        _push.Messages.Clear();

        await ReadAsync(await RespondAsync(team.Family, team.PatientId, id, "seen"));
        await ReadAsync(await RespondAsync(team.Owner, team.PatientId, id, "coming"));
        await SendPushAsync();

        Assert.Equal(["familiar", "responsavel"], _push.Messages.Select(message => message.PushToken).Order());
        Assert.All(_push.Messages, message => Assert.Equal(
            (PushSignal.StopAlarm, null, false), (message.Signal, message.Title, message.Alarm)));
        _push.Messages.Clear();

        await ReadAsync(await CloseEmergencyAsync(team.Owner, team.PatientId, id, "resolved"));
        await ReadAsync(await CloseEmergencyAsync(team.Owner, team.PatientId, id, "resolved"));
        await SendPushAsync();

        Assert.Equal(2, _push.Messages.Count);
        Assert.All(_push.Messages, message => Assert.Equal(
            (PushSignal.EmergencyClosed, "Emergência encerrada: Dona Maria", false),
            (message.Signal, message.Title!, message.Alarm)));
    }

    [Fact]
    public async Task C10_Emergencia_que_chega_encerrada_nao_toca()
    {
        var team = await TeamAsync();
        await RegisterAsync(team.Owner, "responsavel");
        var draft = NewEmergency();
        draft["closed"] = new System.Text.Json.Nodes.JsonObject { ["outcome"] = "mistake" };

        await ReadAsync(await TriggerAsync(team.Caregiver, team.PatientId, draft));
        await SendPushAsync();

        var message = Assert.Single(_push.Messages);
        Assert.Equal(("Emergência encerrada: Dona Maria", false), (message.Title!, message.Alarm));
    }

    [Fact]
    public async Task C7_2_Alarme_calado_nao_volta_a_tocar_na_nova_tentativa()
    {
        var team = await TeamAsync();
        await RegisterAsync(team.Owner, "responsavel");
        var id = Id(await ReadAsync(await TriggerAsync(team.Caregiver, team.PatientId, NewEmergency())));
        _push.Answer = _ => throw new HttpRequestException();
        await SendPushAsync();
        _push.Answer = _ => Task.FromResult(PushResult.Sent);
        _push.Messages.Clear();

        await ReadAsync(await RespondAsync(team.Owner, team.PatientId, id, "seen"));
        _clock.Now = _clock.Now.AddSeconds(10);
        await SendPushAsync();

        Assert.Equal(
            [PushSignal.Notice, PushSignal.StopAlarm],
            _push.Messages.Select(message => message.Signal).Order());
        Assert.DoesNotContain(_push.Messages, message => message.Alarm);
    }

    [Fact]
    public async Task C7_Emergencia_insiste_trinta_vezes()
    {
        var team = await TeamAsync();
        await RegisterAsync(team.Owner, "responsavel");
        await ReadAsync(await TriggerAsync(team.Caregiver, team.PatientId, NewEmergency()));
        _push.Answer = _ => throw new HttpRequestException();

        for (var round = 0; round < 35; round++)
        {
            await SendPushAsync();
            _clock.Now = _clock.Now.AddSeconds(10);
        }

        Assert.Equal(30, _push.Messages.Count);
        Assert.Equal(DeliveryStatus.Failed, (await DeliveryAsync()).Status);
    }

    [Fact]
    public async Task Conta_guarda_so_os_dez_aparelhos_mais_recentes()
    {
        var (client, _) = await SignUpAsync();

        foreach (var number in Enumerable.Range(0, 11))
        {
            _clock.Now = _clock.Now.AddSeconds(1);
            await RegisterAsync(client, $"aparelho-{number}");
        }

        await UsingDatabaseAsync(async database =>
        {
            var tokens = await database.Devices.Select(device => device.PushToken).ToListAsync(Cancellation);
            Assert.Equal(10, tokens.Count);
            Assert.DoesNotContain("aparelho-0", tokens);
        });
    }

    [Fact]
    public async Task Envio_terminado_ha_30_dias_e_apagado()
    {
        var team = await QueuedQuestionAsync();
        await SendPushAsync();
        await AskAsync(team.Caregiver, team.PatientId);

        _clock.Now = _clock.Now.AddDays(29);
        await RunJobsAsync();
        await UsingDatabaseAsync(async database =>
            Assert.Equal(2, await database.Deliveries.CountAsync(Cancellation)));
        _clock.Now = _clock.Now.AddDays(2);
        await RunJobsAsync();

        Assert.Equal(DeliveryStatus.Queued, (await DeliveryAsync()).Status);
    }

    [Fact]
    public async Task Dispatcher_envia_o_que_esta_na_fila()
    {
        await QueuedQuestionAsync();
        var sent = new TaskCompletionSource();
        _push.Answer = _ =>
        {
            sent.TrySetResult();
            return Task.FromResult(PushResult.Sent);
        };
        using var dispatcher = ActivatorUtilities.CreateInstance<DeliveryDispatcher>(_api.Services, _push);

        await dispatcher.StartAsync(Cancellation);
        await sent.Task.WaitAsync(TimeSpan.FromSeconds(5), Cancellation);
        await dispatcher.StopAsync(Cancellation);

        Assert.Single(_push.Messages);
    }

    /// <summary>Uma dúvida na fila para o único aparelho do responsável.</summary>
    private async Task<Team> QueuedQuestionAsync()
    {
        var team = await TeamAsync();
        await RegisterAsync(team.Owner, "celular");
        await AskAsync(team.Caregiver, team.PatientId);
        return team;
    }

    private async Task<Delivery> DeliveryAsync()
    {
        Delivery? delivery = null;
        await UsingDatabaseAsync(async database =>
            delivery = await database.Deliveries.SingleAsync(Cancellation));
        return delivery!;
    }
}
