using System.Net;
using System.Net.Http.Headers;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Zelar.Api.Common;
using Zelar.Api.Jobs;
using Zelar.Api.Modules.Inbox;
using Zelar.Api.Modules.Team;

namespace Zelar.Tests;

/// <summary>As tarefas por horário, que só olham quem precisa, e o que o servidor conta ao app na hora.</summary>
public sealed partial class PatientTests
{
    [Fact]
    public async Task Acordando_so_nas_horas_marcadas_cada_aviso_sai_no_minuto_certo()
    {
        var team = await TeamAsync();
        await AddItemAsync(team.Owner, team.PatientId, "medications", NewMedication());
        var shift = NewShift(team.CaregiverId, Local(3, 14), Local(3, 18));
        await ReadAsync(await PostShiftAsync(team.Owner, team.PatientId, shift));

        var (start, rounds) = (_clock.Now, 0);
        while (_clock.Now < Local(3, 15))
        {
            _clock.Now = await CreateJobs().RunAsync(Cancellation) ?? Local(3, 15);
            rounds++;
        }

        await UsingDatabaseAsync(async database =>
        {
            var notices = await database.InboxItems
                .Where(item => item.PatientId == team.PatientId && item.Kind != InboxKind.ShiftVacant
                    && item.CreatedAt > start)
                .Select(item => new { item.Kind, item.CreatedAt })
                .Distinct()
                .ToListAsync(Cancellation);
            var expected = new[]
            {
                (InboxKind.DoseReminder, Local(2, 8)),
                (InboxKind.LateMedication, Local(2, 9)),
                (InboxKind.LateMedication, Local(2, 9, 30)),
                (InboxKind.ShiftUnconfirmed, Local(2, 14)),
                (InboxKind.DailySummary, Local(2, 20)),
                (InboxKind.DoseReminder, Local(2, 20)),
                (InboxKind.LateMedication, Local(2, 21)),
                (InboxKind.LateMedication, Local(2, 21, 30)),
                (InboxKind.ShiftUnconfirmed, Local(3, 2)),
                (InboxKind.DoseReminder, Local(3, 8)),
                (InboxKind.LateMedication, Local(3, 9)),
                (InboxKind.LateMedication, Local(3, 9, 30)),
                (InboxKind.ShiftReminder, Local(3, 13)),
                (InboxKind.LateShiftStart, Local(3, 14, 30)),
            };
            Assert.Equal(
                expected.OrderBy(notice => notice.Item2).ThenBy(notice => notice.Item1),
                notices.Select(notice => (notice.Kind, notice.CreatedAt))
                    .OrderBy(notice => notice.CreatedAt).ThenBy(notice => notice.Kind));
        });
        // De 30 em 30 s seriam 4.800.
        Assert.InRange(rounds, 1, 60);
    }

    [Fact]
    public async Task Paciente_sem_hora_marcada_nao_e_olhado_ate_algo_mudar_nele()
    {
        var team = await TeamAsync();
        await AddItemAsync(team.Owner, team.PatientId, "medications", NewMedication());
        await UsingDatabaseAsync(database => database.PatientChecks.ExecuteUpdateAsync(
            set => set.SetProperty(check => check.DueAt, Local(9, 0).ToUniversalTime()), Cancellation));

        await RunJobsAtAsync(Local(2, 8));
        Assert.Empty(await KindsOfAsync(team.Caregiver, "dose_reminder"));

        await AddItemAsync(team.Owner, team.PatientId, "medications", NewMedication());
        await RunJobsAsync();
        Assert.Equal(2, (await KindsOfAsync(team.Caregiver, "dose_reminder")).Length);
    }

    [Fact]
    public async Task Duas_instancias_ao_mesmo_tempo_nao_repetem_avisos()
    {
        var team = await TeamAsync();
        await AddItemAsync(team.Owner, team.PatientId, "medications", NewMedication());
        await AdvanceToAsync(Local(2, 8));

        await Task.WhenAll(RunJobsAsync(), RunJobsAsync(), RunJobsAsync());

        Assert.Single(await KindsOfAsync(team.Caregiver, "dose_reminder"));
    }

    [Fact]
    public async Task Mudanca_ainda_sem_commit_na_hora_da_rodada_nao_se_perde()
    {
        var team = await TeamAsync();
        await UsingDatabaseAsync(async database =>
        {
            await using var transaction = await database.Database.BeginTransactionAsync(Cancellation);
            await database.Patients.Where(patient => patient.Id == team.PatientId)
                .ExecuteUpdateAsync(set => set.SetProperty(patient => patient.Nickname, "Maria"), Cancellation);
            await RunJobsAsync();
            await transaction.CommitAsync(Cancellation);
            Assert.True(await PatientSchedule.NextAsync(database, Cancellation) < _clock.Now);
        });

        Assert.True(await CreateJobs().RunAsync(Cancellation) > _clock.Now);
    }

    [Fact]
    public async Task Sem_ouvir_o_banco_o_app_nao_fica_achando_que_esta_conectado()
    {
        var team = await TeamAsync();
        var refused = await team.Family.GetAsync("/api/v1/events", Cancellation);
        Assert.Equal(HttpStatusCode.ServiceUnavailable, refused.StatusCode);

        using var listener = await ListenAsync();
        using var events = await OpenEventsAsync(team.Family);
        var feed = _api.Services.GetRequiredService<ChangeFeed>();
        await UsingDatabaseAsync(database => database.Database.ExecuteSqlAsync(
            $"""
            SELECT pg_terminate_backend(pid) FROM pg_stat_activity
            WHERE datname = current_database() AND query = 'LISTEN zelar_changes'
            """, Cancellation));

        Assert.Null(await NextEventAsync(events));
        Assert.False(feed.IsListening);
        await listener.StopAsync(Cancellation);
    }

    [Fact]
    public async Task O_app_recebe_na_hora_so_o_que_muda_nos_seus_pacientes()
    {
        var team = await TeamAsync();
        var stranger = await TeamAsync();
        using var listener = await ListenAsync();
        using var events = await OpenEventsAsync(team.Family);

        await AddItemAsync(stranger.Owner, stranger.PatientId, "medications", NewMedication());
        await AddItemAsync(team.Owner, team.PatientId, "medications", NewMedication());
        Assert.Equal($$"""data: {"patientId":"{{team.PatientId}}","topic":"care"}""", await NextEventAsync(events));

        await ReadAsync(await TriggerAsync(team.Caregiver, team.PatientId, NewEmergency()));
        string[] topics = ["emergency", "inbox"];
        var received = new HashSet<string>();
        while (!received.IsSupersetOf(topics))
        {
            var line = await NextEventAsync(events);
            Assert.Contains(team.PatientId.ToString(), line);
            received.UnionWith(topics.Where(topic => line!.Contains(topic)));
        }

        await listener.StopAsync(Cancellation);
    }

    [Fact]
    public async Task Quem_sai_da_equipe_para_de_receber_o_que_muda()
    {
        var team = await TeamAsync();
        using var listener = await ListenAsync();
        using var events = await OpenEventsAsync(team.Caregiver);

        await ReadAsync(await team.Owner.DeleteAsync(
            Route(team.PatientId, $"members/{team.CaregiverId}"), Cancellation));

        // O fluxo acaba, e o próximo já nasce sem o paciente.
        while (await NextEventAsync(events) is not null)
        {
        }

        using var after = await OpenEventsAsync(team.Caregiver);
        await AddItemAsync(team.Owner, team.PatientId, "medications", NewMedication());
        await AddNewMemberAsync(await CreatePatientAsync(team.Caregiver), Role.Family);
        Assert.DoesNotContain(team.PatientId.ToString(), await NextEventAsync(after) ?? "");
        await listener.StopAsync(Cancellation);
    }

    [Fact]
    public async Task Uma_mudanca_no_banco_acorda_as_tarefas_e_o_envio()
    {
        var team = await TeamAsync();
        await RegisterAsync(team.Owner, "responsavel");
        using var listener = await ListenAsync();
        var (schedule, delivery) = (
            _api.Services.GetRequiredService<ScheduleBell>(), _api.Services.GetRequiredService<PushBell>());
        // O toque de quem começa a ouvir.
        await schedule.WaitAsync(TimeSpan.FromSeconds(10), Cancellation);
        await delivery.WaitAsync(TimeSpan.FromSeconds(10), Cancellation);

        await AddItemAsync(team.Owner, team.PatientId, "medications", NewMedication());
        Assert.True(await schedule.WaitAsync(TimeSpan.FromSeconds(10), Cancellation));

        await UsingDatabaseAsync(async database =>
        {
            var item = await database.InboxItems.FirstAsync(Cancellation);
            database.Add(new Delivery
            {
                InboxItemId = item.Id,
                Channel = DeliveryChannel.Push,
                NextAttemptAt = _clock.Now,
            });
            await database.SaveChangesAsync(Cancellation);
        });
        Assert.True(await delivery.WaitAsync(TimeSpan.FromSeconds(10), Cancellation));
        await listener.StopAsync(Cancellation);
    }

    private ScheduledJobs CreateJobs() => ActivatorUtilities.CreateInstance<ScheduledJobs>(_api.Services);

    private async Task<ChangeListener> ListenAsync()
    {
        var listener = ActivatorUtilities.CreateInstance<ChangeListener>(_api.Services);
        await listener.StartAsync(Cancellation);
        // O primeiro toque diz que já está ouvindo; devolvido para quem o espera.
        var bell = _api.Services.GetRequiredService<ScheduleBell>();
        Assert.True(await bell.WaitAsync(TimeSpan.FromSeconds(10), Cancellation));
        bell.Ring();
        return listener;
    }

    private static async Task<StreamReader> OpenEventsAsync(HttpClient client)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/v1/events");
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("text/event-stream"));
        var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, Cancellation);
        Assert.Equal("text/event-stream", response.Content.Headers.ContentType!.MediaType);
        var reader = new StreamReader(await response.Content.ReadAsStreamAsync(Cancellation));
        Assert.Equal(":", await reader.ReadLineAsync(Cancellation));
        return reader;
    }

    /// <returns>Nulo quando o servidor encerrou o fluxo.</returns>
    private static async Task<string?> NextEventAsync(StreamReader events)
    {
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(Cancellation);
        limit.CancelAfter(TimeSpan.FromSeconds(30));
        while (await events.ReadLineAsync(limit.Token) is { } line)
        {
            if (line.StartsWith("data:"))
            {
                return line;
            }
        }

        return null;
    }
}
