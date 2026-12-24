using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Zelar.Api.Common;
using Zelar.Api.Jobs;
using Zelar.Api.Modules.Inbox;
using Zelar.Api.Modules.Team;

namespace Zelar.Tests;

/// <summary>SMS aos responsáveis quando a emergência fica sem resposta.</summary>
public sealed partial class PatientTests
{
    private readonly SmsRecorder _sms = new();

    [Fact]
    public async Task C7_3_Sem_resposta_em_2_min_envia_sms()
    {
        var team = await TeamAsync();
        var (_, otherId) = await AddNewMemberAsync(team.PatientId, Role.Responsible);
        await SetPhoneAsync(otherId, "21987654321");
        await ReadAsync(await TriggerAsync(team.Caregiver, team.PatientId, NewEmergency()));
        var bell = _api.Services.GetRequiredService<DeliveryBell>();
        await bell.WaitAsync(TimeSpan.Zero, Cancellation);

        await PassAsync(seconds: 119);
        Assert.Empty(_sms.Messages);
        await PassAsync(seconds: 1);

        Assert.True(await bell.WaitAsync(TimeSpan.Zero, Cancellation));
        Assert.Equal(["11912345678", "21987654321"], _sms.Messages.Select(message => message.Phone).Order());
        Assert.All(_sms.Messages, message => Assert.Equal(
            "Dona Maria: emergencia as 23:00 sem resposta. Abra o Zelar ou ligue.", message.Text));
        var active = await ReadAsync(await GetActiveAsync(team.Owner, team.PatientId));
        Assert.Equal(_clock.Now, active["escalatedAt"]!.GetValue<DateTimeOffset>());
        Assert.False(active["smsFailed"]!.GetValue<bool>());
    }

    [Theory]
    [InlineData("seen")]
    [InlineData("coming")]
    public async Task C7_3_Com_resposta_nao_envia(string action)
    {
        var (team, id) = await UnansweredAsync();
        await ReadAsync(await RespondAsync(team.Family, team.PatientId, id, action));

        await PassAsync(seconds: 600);

        Assert.Empty(_sms.Messages);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task C7_3_Encerrada_nao_envia(bool afterEscalation)
    {
        var (team, id) = await UnansweredAsync();
        _clock.Now = _clock.Now.AddMinutes(2);
        if (afterEscalation)
        {
            await RunJobsAsync();
        }

        await ReadAsync(await CloseEmergencyAsync(team.Owner, team.PatientId, id, "resolved"));
        await PassAsync(seconds: 0);

        Assert.Empty(_sms.Messages);
    }

    [Fact]
    public async Task C7_3_Resposta_entre_a_escalada_e_o_envio_cancela()
    {
        var (team, id) = await UnansweredAsync();
        _clock.Now = _clock.Now.AddMinutes(2);
        await RunJobsAsync();

        await ReadAsync(await RespondAsync(team.Owner, team.PatientId, id, "seen"));
        await SendSmsAsync();

        Assert.Empty(_sms.Messages);
        Assert.Equal(DeliveryStatus.Canceled, (await SmsDeliveryAsync()).Status);
    }

    [Fact]
    public async Task C7_3_Job_e_envio_repetidos_ou_simultaneos_nao_repetem()
    {
        await UnansweredAsync();
        _clock.Now = _clock.Now.AddMinutes(2);

        await Task.WhenAll(RunJobsAsync(), RunJobsAsync());
        await Task.WhenAll(SendSmsAsync(), SendSmsAsync());
        await PassAsync(seconds: 600);

        Assert.Single(_sms.Messages);
    }

    [Fact]
    public async Task C7_3_Toque_novo_nao_adia_o_sms_nem_repete_o_que_ja_cobriu()
    {
        var (team, _) = await UnansweredAsync();
        await PassAsync(seconds: 90);
        await ReadAsync(await TriggerAsync(team.Family, team.PatientId, NewEmergency()));

        await PassAsync(seconds: 30);
        Assert.Single(_sms.Messages);
        await PassAsync(seconds: 90);
        Assert.Single(_sms.Messages);

        await PassAsync(seconds: 90);
        await ReadAsync(await TriggerAsync(team.Family, team.PatientId, NewEmergency()));
        await PassAsync(seconds: 120);
        Assert.Equal(2, _sms.Messages.Count);
    }

    [Fact]
    public async Task C7_3_Conta_do_recebimento_de_cada_disparo()
    {
        var (team, id) = await UnansweredAsync();
        await PassAsync(seconds: 60);
        await ReadAsync(await RespondAsync(team.Owner, team.PatientId, id, "seen"));
        await PassAsync(seconds: 30);
        await ReadAsync(await TriggerAsync(team.Family, team.PatientId, NewEmergency()));

        await PassAsync(seconds: 119);
        Assert.Empty(_sms.Messages);
        await PassAsync(seconds: 1);

        Assert.Single(_sms.Messages);
    }

    [Fact]
    public async Task C7_3_Aviso_substituido_por_toque_novo_nao_cancela_o_sms()
    {
        var (team, _) = await UnansweredAsync();
        _clock.Now = _clock.Now.AddMinutes(2);
        await RunJobsAsync();

        await ReadAsync(await TriggerAsync(team.Family, team.PatientId, NewEmergency()));
        await SendSmsAsync();

        Assert.Single(_sms.Messages);
    }

    [Fact]
    public async Task C7_4_Engano_de_um_disparo_juntado_nao_manda_o_sms_dele()
    {
        var (team, id) = await UnansweredAsync();
        await PassAsync(seconds: 60);
        await ReadAsync(await RespondAsync(team.Owner, team.PatientId, id, "seen"));
        var second = NewEmergency();
        await ReadAsync(await TriggerAsync(team.Family, team.PatientId, second));
        await ReadAsync(await CloseEmergencyAsync(team.Family, team.PatientId, Id(second), "mistake"));

        await PassAsync(seconds: 600);

        Assert.Empty(_sms.Messages);
    }

    [Fact]
    public async Task C7_3_Responsavel_sem_telefone_valido_nao_impede_os_outros()
    {
        var team = await TeamAsync();
        var (_, otherId) = await AddNewMemberAsync(team.PatientId, Role.Responsible);
        await SetPhoneAsync(otherId, "");
        await ReadAsync(await TriggerAsync(team.Caregiver, team.PatientId, NewEmergency()));

        await PassAsync(seconds: 120);

        Assert.Equal("11912345678", Assert.Single(_sms.Messages).Phone);
        await UsingDatabaseAsync(async database => Assert.Equal(
            "invalid_phone",
            (await database.Deliveries.SingleAsync(
                delivery => delivery.Status == DeliveryStatus.Failed, Cancellation)).Error));
        var active = await ReadAsync(await GetActiveAsync(team.Caregiver, team.PatientId));
        Assert.True(active["smsFailed"]!.GetValue<bool>());
    }

    [Fact]
    public async Task C7_3_Falha_do_fornecedor_tem_ate_tres_tentativas()
    {
        var (team, _) = await UnansweredAsync();
        _sms.Answer = () => throw new HttpRequestException("segredo");

        await PassAsync(seconds: 120);
        foreach (var _ in Enumerable.Range(0, 5))
        {
            await PassAsync(seconds: 10);
        }

        Assert.Equal(3, _sms.Messages.Count);
        var delivery = await SmsDeliveryAsync();
        Assert.Equal((DeliveryStatus.Failed, "HttpRequestException"), (delivery.Status, delivery.Error));
        var active = await ReadAsync(await GetActiveAsync(team.Caregiver, team.PatientId));
        Assert.True(active["smsFailed"]!.GetValue<bool>());
    }

    [Fact]
    public async Task C7_3_So_o_responsavel_que_disparou_nao_recebe_sms()
    {
        var team = await TeamAsync();
        await ReadAsync(await TriggerAsync(team.Owner, team.PatientId, NewEmergency()));

        await PassAsync(seconds: 120);

        Assert.Empty(_sms.Messages);
        var active = await ReadAsync(await GetActiveAsync(team.Owner, team.PatientId));
        Assert.NotNull(active["escalatedAt"]);
    }

    [Fact]
    public async Task C1_7_Quem_deixou_de_ser_membro_nao_recebe_sms()
    {
        var team = await TeamAsync();
        var (_, otherId) = await AddNewMemberAsync(team.PatientId, Role.Responsible);
        await ReadAsync(await TriggerAsync(team.Caregiver, team.PatientId, NewEmergency()));
        _clock.Now = _clock.Now.AddMinutes(2);
        await RunJobsAsync();

        await ReadAsync(await team.Owner.DeleteAsync(Route(team.PatientId, $"members/{otherId}"), Cancellation));
        await SendSmsAsync();

        Assert.Single(_sms.Messages);
    }

    [Fact]
    public async Task C7_3_Sms_na_fila_nao_cobre_o_disparo_antes_de_sair()
    {
        var (team, id) = await UnansweredAsync();
        await PassAsync(seconds: 60);
        await ReadAsync(await RespondAsync(team.Owner, team.PatientId, id, "seen"));
        _clock.Now = _clock.Now.AddSeconds(1);
        var second = NewEmergency();
        await ReadAsync(await TriggerAsync(team.Family, team.PatientId, second));
        await PassAsync(seconds: 10);
        await ReadAsync(await TriggerAsync(team.Family, team.PatientId, NewEmergency()));
        _clock.Now = _clock.Now.AddSeconds(110);
        await RunJobsAsync();
        _clock.Now = _clock.Now.AddSeconds(10);
        await RunJobsAsync();

        await ReadAsync(await CloseEmergencyAsync(team.Family, team.PatientId, Id(second), "mistake"));
        await SendSmsAsync();
        Assert.Empty(_sms.Messages);
        await PassAsync(seconds: 0);

        Assert.Single(_sms.Messages);
    }

    [Fact]
    public async Task C7_3_No_maximo_cinco_sms_por_hora_para_cada_responsavel()
    {
        var (team, _) = await UnansweredAsync();
        await PassAsync(seconds: 120);
        foreach (var _ in Enumerable.Range(0, 6))
        {
            await ReadAsync(await TriggerAsync(team.Family, team.PatientId, NewEmergency()));
            await PassAsync(seconds: 120);
        }

        Assert.Equal(5, _sms.Messages.Count);
        await AddNewMemberAsync(team.PatientId, Role.Responsible);
        await ReadAsync(await TriggerAsync(team.Family, team.PatientId, NewEmergency()));
        await PassAsync(seconds: 120);
        Assert.Equal(6, _sms.Messages.Count);

        await AdvanceToAsync(_clock.Now.AddHours(1));
        await ReadAsync(await TriggerAsync(team.Family, team.PatientId, NewEmergency()));
        await PassAsync(seconds: 120);
        Assert.Equal(8, _sms.Messages.Count);
    }

    [Theory]
    [InlineData("Vó Conceição 😀 [2]", "Vo Conceicao  2")]
    [InlineData("Бабушка", "Paciente")]
    public async Task C7_3_Sms_so_usa_o_alfabeto_de_um_sms(string nickname, string expected)
    {
        var (team, _) = await UnansweredAsync();
        await SetNicknameAsync(team.PatientId, nickname);

        await PassAsync(seconds: 120);

        Assert.StartsWith($"{expected}: emergencia as ", Assert.Single(_sms.Messages).Text);
    }

    [Fact]
    public void C7_3_Apelido_longo_e_cortado_para_caber_em_um_sms()
    {
        var text = SmsText.UnansweredEmergency(new string('a', 200), "23:00");

        Assert.Equal(160, text.Length);
        Assert.EndsWith(": emergencia as 23:00 sem resposta. Abra o Zelar ou ligue.", text);
    }

    /// <summary>Uma emergência da cuidadora, com um só responsável a avisar.</summary>
    private async Task<(Team Team, Guid EmergencyId)> UnansweredAsync()
    {
        var team = await TeamAsync();
        var emergency = await ReadAsync(await TriggerAsync(team.Caregiver, team.PatientId, NewEmergency()));
        return (team, Id(emergency));
    }

    private async Task PassAsync(int seconds)
    {
        _clock.Now = _clock.Now.AddSeconds(seconds);
        await RunJobsAsync();
        await SendSmsAsync();
    }

    private Task SendSmsAsync() => UsingDatabaseAsync(database =>
        SmsOutbox.SendDueAsync(database, _sms, _clock, NullLogger.Instance, Cancellation));

    private Task SetPhoneAsync(Guid userId, string phone) => UsingDatabaseAsync(database =>
        database.Users.Where(user => user.Id == userId)
            .ExecuteUpdateAsync(set => set.SetProperty(user => user.Phone, phone), Cancellation));

    private Task SetNicknameAsync(Guid patientId, string nickname) => UsingDatabaseAsync(database =>
        database.Patients.Where(patient => patient.Id == patientId)
            .ExecuteUpdateAsync(set => set.SetProperty(patient => patient.Nickname, nickname), Cancellation));

    private async Task<Delivery> SmsDeliveryAsync()
    {
        Delivery? delivery = null;
        await UsingDatabaseAsync(async database => delivery = await database.Deliveries.SingleAsync(
            entity => entity.Channel == DeliveryChannel.Sms, Cancellation));
        return delivery!;
    }

    private sealed class SmsRecorder : ISmsSender
    {
        private readonly Lock _lock = new();

        public List<SmsMessage> Messages { get; } = [];

        public Action Answer { get; set; } = () => { };

        public Task SendAsync(SmsMessage message, CancellationToken cancellationToken)
        {
            lock (_lock)
            {
                Messages.Add(message);
            }

            Answer();
            return Task.CompletedTask;
        }
    }
}
