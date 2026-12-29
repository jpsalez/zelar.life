using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Zelar.Api.Common;
using Zelar.Api.Jobs;
using Zelar.Api.Modules.Inbox;
using Zelar.Api.Modules.Team;

namespace Zelar.Tests;

/// <summary>E-mail aos responsáveis quando a emergência fica sem resposta.</summary>
public sealed partial class PatientTests
{
    private readonly EmailRecorder _emails = new();

    [Fact]
    public async Task C7_3_Sem_resposta_em_2_min_envia_email()
    {
        var team = await TeamAsync();
        var (_, otherId) = await AddNewMemberAsync(team.PatientId, Role.Responsible);
        await SetEmailAsync(otherId, "outra@exemplo.com");
        var owner = await ReadAsync(await team.Owner.GetAsync("/api/v1/auth/me", Cancellation));
        await ReadAsync(await TriggerAsync(team.Caregiver, team.PatientId, NewEmergency()));
        var bell = _api.Services.GetRequiredService<EmailBell>();
        await bell.WaitAsync(TimeSpan.Zero, Cancellation);

        await PassAsync(seconds: 119);
        Assert.Empty(_emails.Messages);
        await PassAsync(seconds: 1);

        Assert.True(await bell.WaitAsync(TimeSpan.Zero, Cancellation));
        Assert.Equal(
            new[] { owner["email"]!.GetValue<string>(), "outra@exemplo.com" }.Order(),
            _emails.Messages.Select(message => message.To).Order());
        Assert.All(_emails.Messages, message => Assert.Equal(
            ("Emergência sem resposta no Zelar",
                "Dona Maria: emergência às 23:00 sem resposta.\n\nAbra o Zelar ou ligue.\nhttp://localhost:5173"),
            (message.Subject, message.Body)));
        var active = await ReadAsync(await GetActiveAsync(team.Owner, team.PatientId));
        Assert.Equal(_clock.Now, active["escalatedAt"]!.GetValue<DateTimeOffset>());
        Assert.False(active["emailFailed"]!.GetValue<bool>());
    }

    [Theory]
    [InlineData("seen")]
    [InlineData("coming")]
    public async Task C7_3_Com_resposta_nao_envia(string action)
    {
        var (team, id) = await UnansweredAsync();
        await ReadAsync(await RespondAsync(team.Family, team.PatientId, id, action));

        await PassAsync(seconds: 600);

        Assert.Empty(_emails.Messages);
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

        Assert.Empty(_emails.Messages);
    }

    [Fact]
    public async Task C7_3_Resposta_entre_a_escalada_e_o_envio_cancela()
    {
        var (team, id) = await UnansweredAsync();
        _clock.Now = _clock.Now.AddMinutes(2);
        await RunJobsAsync();

        await ReadAsync(await RespondAsync(team.Owner, team.PatientId, id, "seen"));
        await SendEmailsAsync();

        Assert.Empty(_emails.Messages);
        Assert.Equal(DeliveryStatus.Canceled, (await EmailDeliveryAsync()).Status);
    }

    [Fact]
    public async Task C7_3_Job_e_envio_repetidos_ou_simultaneos_nao_repetem()
    {
        await UnansweredAsync();
        _clock.Now = _clock.Now.AddMinutes(2);

        await Task.WhenAll(RunJobsAsync(), RunJobsAsync());
        await Task.WhenAll(SendEmailsAsync(), SendEmailsAsync());
        await PassAsync(seconds: 600);

        Assert.Single(_emails.Messages);
    }

    [Fact]
    public async Task C7_3_Toque_novo_nao_adia_o_email_nem_repete_o_que_ja_cobriu()
    {
        var (team, _) = await UnansweredAsync();
        await PassAsync(seconds: 90);
        await ReadAsync(await TriggerAsync(team.Family, team.PatientId, NewEmergency()));

        await PassAsync(seconds: 30);
        Assert.Single(_emails.Messages);
        await PassAsync(seconds: 90);
        Assert.Single(_emails.Messages);

        await PassAsync(seconds: 90);
        await ReadAsync(await TriggerAsync(team.Family, team.PatientId, NewEmergency()));
        await PassAsync(seconds: 120);
        Assert.Equal(2, _emails.Messages.Count);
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
        Assert.Empty(_emails.Messages);
        await PassAsync(seconds: 1);

        Assert.Single(_emails.Messages);
    }

    [Fact]
    public async Task C7_3_Aviso_substituido_por_toque_novo_nao_cancela_o_email()
    {
        var (team, _) = await UnansweredAsync();
        _clock.Now = _clock.Now.AddMinutes(2);
        await RunJobsAsync();

        await ReadAsync(await TriggerAsync(team.Family, team.PatientId, NewEmergency()));
        await SendEmailsAsync();

        Assert.Single(_emails.Messages);
    }

    [Fact]
    public async Task C7_4_Engano_de_um_disparo_juntado_nao_manda_o_email_dele()
    {
        var (team, id) = await UnansweredAsync();
        await PassAsync(seconds: 60);
        await ReadAsync(await RespondAsync(team.Owner, team.PatientId, id, "seen"));
        var second = NewEmergency();
        await ReadAsync(await TriggerAsync(team.Family, team.PatientId, second));
        await ReadAsync(await CloseEmergencyAsync(team.Family, team.PatientId, Id(second), "mistake"));

        await PassAsync(seconds: 600);

        Assert.Empty(_emails.Messages);
    }

    [Fact]
    public async Task C7_3_Responsavel_com_endereco_recusado_nao_impede_os_outros()
    {
        var team = await TeamAsync();
        var (_, otherId) = await AddNewMemberAsync(team.PatientId, Role.Responsible);
        await SetEmailAsync(otherId, "recusado@exemplo.com");
        await ReadAsync(await TriggerAsync(team.Caregiver, team.PatientId, NewEmergency()));
        _emails.Answer = to =>
        {
            if (to == "recusado@exemplo.com")
            {
                throw new FormatException();
            }
        };

        await PassAsync(seconds: 120);
        foreach (var _ in Enumerable.Range(0, 9))
        {
            await PassAsync(seconds: 30);
        }

        Assert.Single(_emails.Messages, message => message.To != "recusado@exemplo.com");
        await UsingDatabaseAsync(async database => Assert.Equal(
            "FormatException",
            (await database.Deliveries.SingleAsync(
                delivery => delivery.Status == DeliveryStatus.Failed, Cancellation)).Error));
        var active = await ReadAsync(await GetActiveAsync(team.Caregiver, team.PatientId));
        Assert.True(active["emailFailed"]!.GetValue<bool>());
    }

    [Fact]
    public async Task C7_3_Falha_do_fornecedor_tem_ate_dez_tentativas()
    {
        var (team, _) = await UnansweredAsync();
        _emails.Answer = _ => throw new HttpRequestException("segredo");

        await PassAsync(seconds: 120);
        foreach (var _ in Enumerable.Range(0, 12))
        {
            await PassAsync(seconds: 30);
        }

        Assert.Equal(10, _emails.Messages.Count);
        var delivery = await EmailDeliveryAsync();
        Assert.Equal((DeliveryStatus.Failed, "HttpRequestException"), (delivery.Status, delivery.Error));
        var active = await ReadAsync(await GetActiveAsync(team.Caregiver, team.PatientId));
        Assert.True(active["emailFailed"]!.GetValue<bool>());
    }

    [Fact]
    public async Task C7_3_So_o_responsavel_que_disparou_nao_recebe_email()
    {
        var team = await TeamAsync();
        await ReadAsync(await TriggerAsync(team.Owner, team.PatientId, NewEmergency()));

        await PassAsync(seconds: 120);

        Assert.Empty(_emails.Messages);
        var active = await ReadAsync(await GetActiveAsync(team.Owner, team.PatientId));
        Assert.NotNull(active["escalatedAt"]);
    }

    [Fact]
    public async Task C1_7_Quem_deixou_de_ser_membro_nao_recebe_email()
    {
        var team = await TeamAsync();
        var (_, otherId) = await AddNewMemberAsync(team.PatientId, Role.Responsible);
        await ReadAsync(await TriggerAsync(team.Caregiver, team.PatientId, NewEmergency()));
        _clock.Now = _clock.Now.AddMinutes(2);
        await RunJobsAsync();

        await ReadAsync(await team.Owner.DeleteAsync(Route(team.PatientId, $"members/{otherId}"), Cancellation));
        await SendEmailsAsync();

        Assert.Single(_emails.Messages);
    }

    [Fact]
    public async Task C7_3_Email_na_fila_nao_cobre_o_disparo_antes_de_sair()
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
        await SendEmailsAsync();
        Assert.Empty(_emails.Messages);
        await PassAsync(seconds: 0);

        Assert.Single(_emails.Messages);
    }

    [Fact]
    public async Task C7_3_No_maximo_cinco_emails_por_hora_para_cada_responsavel()
    {
        var (team, _) = await UnansweredAsync();
        await PassAsync(seconds: 120);
        foreach (var _ in Enumerable.Range(0, 6))
        {
            await ReadAsync(await TriggerAsync(team.Family, team.PatientId, NewEmergency()));
            await PassAsync(seconds: 120);
        }

        Assert.Equal(5, _emails.Messages.Count);
        await AddNewMemberAsync(team.PatientId, Role.Responsible);
        await ReadAsync(await TriggerAsync(team.Family, team.PatientId, NewEmergency()));
        await PassAsync(seconds: 120);
        Assert.Equal(6, _emails.Messages.Count);

        await AdvanceToAsync(_clock.Now.AddHours(1));
        await ReadAsync(await TriggerAsync(team.Family, team.PatientId, NewEmergency()));
        await PassAsync(seconds: 120);
        Assert.Equal(8, _emails.Messages.Count);
    }

    [Theory]
    [InlineData("Vó Conceição 😀 [2]")]
    [InlineData("Бабушка")]
    public async Task C7_3_Email_leva_o_apelido_como_cadastrado_so_no_corpo(string nickname)
    {
        var (team, _) = await UnansweredAsync();
        await SetNicknameAsync(team.PatientId, nickname);

        await PassAsync(seconds: 120);

        var message = Assert.Single(_emails.Messages);
        Assert.StartsWith($"{nickname}: emergência às ", message.Body);
        Assert.DoesNotContain(nickname, message.Subject);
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
        await SendEmailsAsync();
    }

    private Task SendEmailsAsync() => UsingDatabaseAsync(database => EmailOutbox.SendDueAsync(
        database, _emails, "http://localhost:5173", _clock, NullLogger.Instance, Cancellation));

    private Task SetEmailAsync(Guid userId, string email) => UsingDatabaseAsync(database =>
        database.Users.Where(user => user.Id == userId)
            .ExecuteUpdateAsync(set => set.SetProperty(user => user.Email, email), Cancellation));

    private Task SetNicknameAsync(Guid patientId, string nickname) => UsingDatabaseAsync(database =>
        database.Patients.Where(patient => patient.Id == patientId)
            .ExecuteUpdateAsync(set => set.SetProperty(patient => patient.Nickname, nickname), Cancellation));

    private async Task<Delivery> EmailDeliveryAsync()
    {
        Delivery? delivery = null;
        await UsingDatabaseAsync(async database => delivery = await database.Deliveries.SingleAsync(
            entity => entity.Channel == DeliveryChannel.Email, Cancellation));
        return delivery!;
    }

    private sealed class EmailRecorder : IEmailSender
    {
        private readonly Lock _lock = new();

        public List<(string To, string Subject, string Body)> Messages { get; } = [];

        public Action<string> Answer { get; set; } = _ => { };

        public Task SendAsync(string to, string subject, string body, CancellationToken cancellationToken)
        {
            lock (_lock)
            {
                Messages.Add((to, subject, body));
            }

            Answer(to);
            return Task.CompletedTask;
        }
    }
}
