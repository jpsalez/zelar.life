using System.Net;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using Zelar.Api.Common;
using Zelar.Api.Modules.Assistant;
using Zelar.Api.Modules.Records;
using Zelar.Api.Modules.Team;

namespace Zelar.Tests;

/// <summary>O assistente grava cuidado (nível 2): as regras das telas, o cartão e o desfazer.</summary>
public sealed partial class PatientTests
{
    [Fact]
    public async Task C8_4_Registro_tem_cartao_auditoria_acao_e_desfazer()
    {
        BeforeTheEveningDose();
        var team = await TeamAsync();
        var taskId = await MedicationTaskAsync(team.Owner, team.PatientId);

        var run = await RunToolAsync(
            team.Caregiver, team.PatientId, "record_care",
            CareInput("medication", taskId, statedDose: "1 comprimido"));

        Assert.False(run.IsError, run.Result);
        var card = Assert.Single(run.Reply["saved"]!.AsArray())!;
        Assert.Equal(("record", "Losartana 50 mg"), (Text(card, "kind"), Text(card, "title")));
        Assert.Contains("1 comprimido", Text(card, "detail"));
        Assert.Contains("dose das 20:00", Text(card, "detail"));
        var record = (await TodayTaskAsync(team.Owner, team.PatientId, taskId))["record"]!;
        Assert.Equal("assistant", Text(record["by"]!, "via"));
        await UsingDatabaseAsync(async database =>
        {
            var entry = await database.AuditEntries.SingleAsync(
                entry => entry.EntityType == nameof(CareRecord), Cancellation);
            Assert.Equal(("create", AuditVia.Assistant), (entry.Action, entry.Via));
        });
        var action = Assert.Single(await ActionsAsync(team.Owner, team.PatientId));
        Assert.Equal(("record_care", "Carla"), (Text(action, "tool"), Text(action, "userName").Split(' ')[0]));
        Assert.DoesNotContain("Como está?", action.ToJsonString());

        var undone = await ReadAsync(await UndoMessageAsync(team.Caregiver, team.PatientId, Id(run.Reply)));
        var again = await ReadAsync(await UndoMessageAsync(team.Caregiver, team.PatientId, Id(run.Reply)));

        Assert.Equal("undone", Text(undone, "resolved"));
        Assert.Equal(undone.ToJsonString(), again.ToJsonString());
        Assert.Equal("pending", Text(await TodayTaskAsync(team.Owner, team.PatientId, taskId), "status"));
        Assert.NotNull(Assert.Single(await ActionsAsync(team.Owner, team.PatientId))["undoneAt"]);
    }

    [Fact]
    public async Task C8_4_Recusa_depois_de_gravar_mantem_a_gravacao_no_historico()
    {
        var team = await TeamAsync();
        _model.Call("record_care", CareInput("hygiene"));
        _model.Stop("refusal");

        var reply = await ReadAsync(await SendAsync(team.Caregiver, team.PatientId, "Fiz a higiene"));
        await ReadAsync(await SendAsync(team.Caregiver, team.PatientId, "E agora?"));

        Assert.StartsWith("Gravei", Text(reply, "text"));
        Assert.Single(reply["saved"]!.AsArray());
        Assert.Contains("record_care", _model.Requests[^1]["messages"]!.ToJsonString());
    }

    [Fact]
    public async Task C3_8_Depois_do_prazo_nem_o_responsavel_desfaz_pelo_assistente()
    {
        var team = await TeamAsync();
        var run = await RunToolAsync(team.Owner, team.PatientId, "record_care", CareInput("hygiene"));
        await LaterAsync(TimeSpan.FromHours(25), team.Owner);

        await AssertErrorAsync(
            await UndoMessageAsync(team.Owner, team.PatientId, Id(run.Reply)),
            HttpStatusCode.Conflict, "undo_expired");

        Assert.Equal(1, await CountRecordsAsync());
    }

    [Fact]
    public async Task Reenvio_de_turno_perdido_devolve_o_que_gravou_sem_chamar_o_modelo()
    {
        var team = await TeamAsync();
        var id = Guid.CreateVersion7();
        _model.Stop(
            "tool_use",
            new { type = "tool_use", id = "a", name = "record_care", input = CareInput("hygiene") },
            new { type = "tool_use", id = "b", name = "record_care", input = CareInput("walk") });
        var reply = await ReadAsync(await SendAsync(team.Caregiver, team.PatientId, "Banho e passeio", id));
        // Como se o processo tivesse caído depois de gravar e antes de fechar o turno.
        await UsingDatabaseAsync(async database =>
        {
            await database.AssistantMessages.ExecuteDeleteAsync(Cancellation);
            await database.AssistantTurns.ExecuteUpdateAsync(
                set => set.SetProperty(turn => turn.Status, TurnStatus.Failed), Cancellation);
        });
        var calls = _model.Requests.Count;

        var resent = await ReadAsync(await SendAsync(team.Caregiver, team.PatientId, "Banho e passeio", id));

        Assert.Equal(reply["saved"]!.ToJsonString(), resent["saved"]!.ToJsonString());
        Assert.Equal(2, resent["saved"]!.AsArray().Count);
        Assert.StartsWith("Gravei", Text(resent, "text"));
        Assert.Equal(calls, _model.Requests.Count);
        Assert.Equal(2, await CountRecordsAsync());
    }

    [Fact]
    public async Task Desfazer_fora_do_prazo_e_de_conversa_alheia_e_recusado()
    {
        var team = await TeamAsync();
        var run = await RunToolAsync(team.Caregiver, team.PatientId, "record_care", CareInput("hygiene"));
        var (outsider, _) = await SignUpAsync();

        await AssertErrorAsync(
            await UndoMessageAsync(team.Owner, team.PatientId, Id(run.Reply)),
            HttpStatusCode.NotFound, "not_found");
        await AssertErrorAsync(
            await UndoMessageAsync(outsider, team.PatientId, Id(run.Reply)), HttpStatusCode.NotFound, "not_found");
        await LaterAsync(TimeSpan.FromHours(25), team.Caregiver);
        await AssertErrorAsync(
            await UndoMessageAsync(team.Caregiver, team.PatientId, Id(run.Reply)),
            HttpStatusCode.Conflict, "undo_expired");
        Assert.Equal(1, await CountRecordsAsync());
    }

    [Fact]
    public async Task Desfazer_nao_apaga_a_correcao_de_outra_pessoa()
    {
        var team = await TeamAsync();
        var run = await RunToolAsync(team.Caregiver, team.PatientId, "record_care", CareInput("mood", data: new
        {
            mood = new { mood = "down" },
        }));
        var recordId = JsonNode.Parse(run.Result)!["id"]!.GetValue<Guid>();
        var record = await GetAsync(team.Owner, Route(team.PatientId, $"records/{recordId}"));
        await ReadAsync(await PutRecordAsync(team.Owner, team.PatientId, record, NewChange(record)));

        await AssertErrorAsync(
            await UndoMessageAsync(team.Caregiver, team.PatientId, Id(run.Reply)),
            HttpStatusCode.Conflict, "conflict");

        Assert.Equal(1, await CountRecordsAsync());
    }

    [Fact]
    public async Task So_o_responsavel_ve_as_acoes_do_assistente()
    {
        var team = await TeamAsync();

        foreach (var client in new[] { team.Caregiver, team.Family })
        {
            await AssertErrorAsync(
                await client.GetAsync(Route(team.PatientId, "assistant/actions"), Cancellation),
                HttpStatusCode.Forbidden, "forbidden");
        }
    }

    /// <summary>19:00: o remédio criado agora já vale na dose das 20:00.</summary>
    private void BeforeTheEveningDose() => _clock.Now = _clock.Now.AddHours(-4);

    private static object CareInput(
        string type, string taskId = "", string at = "", string status = "done", string statedDose = "",
        string reason = "", object? data = null, string medicationName = "",
        string differentFromPlan = "") => new
        {
            taskId,
            medicationName,
            differentFromPlan,
            type,
            at,
            status,
            reason,
            note = "",
            statedDose,
            overLimitReason = "",
            data = data ?? new { },
        };

    private Task<ToolRun> RunToolAsync(HttpClient client, Guid patientId, string tool, object input) =>
        RunToolAsync(client, patientId, tool, JsonSerializer.Serialize(input));

    private async Task LaterAsync(TimeSpan time, HttpClient client)
    {
        _clock.Now += time;
        await SignInAsync(client, _accounts.Single(account => account.Client == client).Email);
    }

    private static async Task<JsonNode> TodayTaskAsync(HttpClient client, Guid patientId, string taskId) =>
        (await GetAsync(client, Route(patientId, $"tasks?date={Day}"))).AsArray()
            .Single(task => Text(task!, "id") == taskId)!;

    private async Task<int> CountRecordsAsync()
    {
        var count = 0;
        await UsingDatabaseAsync(async database =>
            count = await database.CareRecords.CountAsync(record => record.DeletedAt == null, Cancellation));
        return count;
    }

    private static Task<HttpResponseMessage> UndoMessageAsync(HttpClient client, Guid patientId, Guid messageId) =>
        client.PostAsync($"{Messages(patientId)}/{messageId}/undo", null, Cancellation);

    private static async Task<JsonNode[]> ActionsAsync(HttpClient client, Guid patientId) =>
        [.. (await GetAsync(client, Route(patientId, "assistant/actions"))).AsArray().Select(action => action!)];
}
