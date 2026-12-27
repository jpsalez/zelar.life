using System.Buffers.Text;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Zelar.Api.Common;
using Zelar.Api.Modules.Inbox;
using Zelar.Api.Modules.Team;

namespace Zelar.Tests;

/// <summary>Push: aparelhos, texto e envio da fila.</summary>
public sealed partial class PatientTests
{
    private readonly PushRecorder _push = new();

    [Fact]
    public async Task C6_Cada_item_gera_um_envio_por_aparelho()
    {
        var team = await TeamAsync();
        await RegisterAsync(team.Owner, "celular", "tablet");

        await AskAsync(team.Caregiver, team.PatientId);
        await SendPushAsync();
        await SendPushAsync();

        Assert.Equal(["celular", "tablet"], _push.Messages.Select(message => message.PushToken).Order());
        var item = Assert.Single(await InboxAsync(team.Owner));
        var message = _push.Messages.First();
        Assert.Equal(
            ("Nova dúvida: Dona Maria", Id(item), team.PatientId, "/caixa-de-entrada"),
            (message.Title, message.InboxItemId, message.PatientId, message.Link));
        Assert.StartsWith("question:", message.Tag);
    }

    [Theory]
    [InlineData("https://fcm.googleapis.com/fcm/send/abc", HttpStatusCode.NoContent)]
    [InlineData("https://interno.exemplo/abc", HttpStatusCode.BadRequest)]
    public async Task C6_Navegador_so_se_inscreve_com_provedor_conhecido(string endpoint, HttpStatusCode expected)
    {
        var (client, _) = await SignUpAsync();
        var pushToken = Base64Url.EncodeToString(
            JsonSerializer.SerializeToUtf8Bytes(new { endpoint, p256dh = "a", auth = "b" }));

        var response = await client.PutAsJsonAsync(
            "/api/v1/devices", new { pushToken, platform = "web", appVersion = "1" }, Cancellation);

        Assert.Equal(expected, response.StatusCode);
    }

    [Fact]
    public async Task C6_Sem_chaves_configuradas_o_navegador_nao_e_convidado_a_se_inscrever()
    {
        var (client, _) = await SignUpAsync();

        var response = await client.GetFromJsonAsync<JsonElement>("/api/v1/devices/key", Cancellation);

        Assert.Equal(JsonValueKind.Null, response.GetProperty("publicKey").ValueKind);
    }

    [Fact]
    public async Task C6_Push_de_cada_tipo_leva_so_o_tipo_e_o_paciente()
    {
        var (owner, ownerId) = await SignUpAsync();
        var patientId = await CreatePatientAsync(owner);
        await RegisterAsync(owner, "celular");
        var kinds = Enum.GetValues<InboxKind>().Except([InboxKind.DailySummary, InboxKind.LateGroup]).ToArray();

        await UsingDatabaseAsync(async database =>
        {
            foreach (var kind in kinds.Append(InboxKind.DailySummary))
            {
                var notice = new Notice(
                    patientId, kind, SubjectTypes.Record, kind.ToString(), kind.ToString(), "segredo", "segredo",
                    _clock.Now);
                await Notifier.NotifyAsync(database, notice, [ownerId], _clock.Now, Cancellation);
            }

            await database.SaveChangesAsync(Cancellation);
        });
        await SendPushAsync();

        // O resumo do dia não sai do app.
        Assert.Equal(kinds.Length, _push.Messages.Count);
        Assert.All(_push.Messages, message => Assert.EndsWith(": Dona Maria", message.Title));
        Assert.DoesNotContain("segredo", JsonSerializer.Serialize(_push.Messages));
    }

    // O relato é da 5.3; o texto livre de hoje é o da ocorrência, e o nome do remédio vai no aviso da dose.
    [Fact]
    public async Task C6_Push_de_relato_sem_texto()
    {
        var team = await TeamAsync();
        await RegisterAsync(team.Owner, "responsavel");
        await RegisterAsync(team.Caregiver, "cuidadora");
        await AddItemAsync(team.Owner, team.PatientId, "medications", NewMedication());
        await ReadAsync(await PostRecordAsync(team.Caregiver, team.PatientId, NewRecord("incident")));

        await RunJobsAtAsync(Local(2, 8));
        await SendPushAsync();

        var sent = JsonSerializer.Serialize(_push.Messages);
        Assert.DoesNotContain("Losartana", sent);
        Assert.DoesNotContain("Queda", sent);
        Assert.Contains(_push.Messages, message => message.Title == "Nova ocorrência: Dona Maria");
        Assert.Contains(_push.Messages, message => message.Title == "Hora do remédio: Dona Maria");
    }

    [Fact]
    public async Task Resolvido_antes_do_envio_cancela()
    {
        var team = await TeamAsync();
        await RegisterAsync(team.Owner, "responsavel");
        await RegisterAsync(team.Caregiver, "cuidadora");
        var question = await AskAsync(team.Caregiver, team.PatientId);

        await ReadAsync(await AnswerQuestionAsync(team.Owner, team.PatientId, question, "Pode sim"));
        await SendPushAsync();

        Assert.Equal("cuidadora", Assert.Single(_push.Messages).PushToken);
    }

    [Fact]
    public async Task C1_7_Ex_membro_nao_recebe_push()
    {
        var team = await TeamAsync();
        var (family, familyId) = await AddNewMemberAsync(team.PatientId, Role.Family);
        await RegisterAsync(family, "familiar");
        await ReadAsync(await PostRecordAsync(team.Caregiver, team.PatientId, NewRecord("incident")));

        await team.Owner.DeleteAsync(Route(team.PatientId, $"members/{familyId}"), Cancellation);
        await SendPushAsync();

        Assert.Empty(_push.Messages);
    }

    [Fact]
    public async Task Token_passa_a_quem_entra_no_aparelho_e_so_o_dono_remove()
    {
        var team = await TeamAsync();
        await RegisterAsync(team.Owner, "celular");
        await AskAsync(team.Caregiver, team.PatientId);
        await RegisterAsync(team.Family, "celular");

        await team.Owner.DeleteAsync("/api/v1/devices/celular", Cancellation);
        await SendPushAsync();

        Assert.Empty(_push.Messages);
        await UsingDatabaseAsync(async database => Assert.Single(await database.Devices.ToListAsync(Cancellation)));
        var removed = await team.Family.DeleteAsync("/api/v1/devices/celular", Cancellation);
        var repeated = await team.Family.DeleteAsync("/api/v1/devices/celular", Cancellation);
        Assert.Equal(HttpStatusCode.NoContent, removed.StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, repeated.StatusCode);
        await UsingDatabaseAsync(async database => Assert.Empty(await database.Devices.ToListAsync(Cancellation)));
    }

    [Fact]
    public async Task Registrar_duas_vezes_ao_mesmo_tempo_guarda_um_aparelho()
    {
        var (client, _) = await SignUpAsync();

        await Task.WhenAll(RegisterAsync(client, "celular"), RegisterAsync(client, "celular"));

        await UsingDatabaseAsync(async database => Assert.Single(await database.Devices.ToListAsync(Cancellation)));
    }

    [Theory]
    [InlineData("", "android", "1.0")]
    [InlineData("com/barra", "android", "1.0")]
    [InlineData("celular", "ios", "1.0")]
    [InlineData("celular", "android", "")]
    [InlineData("celular\0", "android", "1.0")]
    public async Task Invalid_device_is_refused(string pushToken, string platform, string appVersion)
    {
        var (client, _) = await SignUpAsync();

        var response = await client.PutAsJsonAsync(
            "/api/v1/devices", new { pushToken, platform, appVersion }, Cancellation);

        await AssertErrorAsync(response, HttpStatusCode.BadRequest, "validation");
    }

    private async Task RegisterAsync(HttpClient client, params string[] tokens)
    {
        foreach (var pushToken in tokens)
        {
            var response = await client.PutAsJsonAsync(
                "/api/v1/devices", new { pushToken, platform = "android", appVersion = "1.0" }, Cancellation);
            Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        }
    }

    private Task SendPushAsync() => UsingDatabaseAsync(database =>
        PushOutbox.SendDueAsync(database, _push, _clock, NullLogger.Instance, Cancellation));

    private sealed class PushRecorder : IPushSender
    {
        private readonly Lock _lock = new();

        public List<PushMessage> Messages { get; } = [];

        public Func<PushMessage, Task<PushResult>> Answer { get; set; } = _ => Task.FromResult(PushResult.Sent);

        public Task<PushResult> SendAsync(PushMessage message, CancellationToken cancellationToken)
        {
            lock (_lock)
            {
                Messages.Add(message);
            }

            return Answer(message);
        }
    }
}
