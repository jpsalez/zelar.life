using System.Net;
using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;

namespace Zelar.Tests;

/// <summary>Atraso e motivo, tarefa avulsa, observação na passagem e a busca fora dos fatos.</summary>
public sealed partial class PatientTests
{
    [Fact]
    public async Task Atraso_pede_o_motivo_e_desfazer_o_motivo_nao_prende_o_registro()
    {
        var (team, taskId) = await LateTaskAsync();

        var tasks = await RunToolAsync(team.Caregiver, team.PatientId, "get_day_tasks", Today);
        var record = await RunToolAsync(team.Caregiver, team.PatientId, "record_care", CareInput("hygiene", taskId));
        Assert.False(record.IsError, record.Result);
        var input = new { recordId = record.Json["id"]!.GetValue<string>(), reason = "Estava dormindo" };
        var reason = await RunToolAsync(team.Caregiver, team.PatientId, "add_delay_reason", input);
        var twice = await RunToolAsync(team.Caregiver, team.PatientId, "add_delay_reason", input);

        Assert.False(record.IsError, record.Result);
        Assert.True(Flag(tasks.Json["tasks"]!.AsArray().Single()!, "late"), tasks.Result);
        Assert.False(record.IsError, record.Result);
        Assert.Equal(120, record.Json["atrasoMinutos"]!.GetValue<int>());
        Assert.True(Flag(record.Json, "perguntarMotivo"));
        Assert.Contains(
            "motivo do atraso: Estava dormindo", Text(reason.Reply["saved"]![0]!, "detail"));
        Assert.True(twice.IsError);

        await ReadAsync(await UndoMessageAsync(team.Caregiver, team.PatientId, Id(reason.Reply)));
        var stored = (await TodayTaskAsync(team.Owner, team.PatientId, taskId))["record"]!;
        Assert.Null(stored["reason"]);
        await ReadAsync(await UndoMessageAsync(team.Caregiver, team.PatientId, Id(record.Reply)));
        Assert.Equal(0, await CountRecordsAsync());
    }

    [Fact]
    public async Task Motivo_so_no_registro_proprio_ou_pelo_responsavel()
    {
        var (team, taskId) = await LateTaskAsync();
        var other = await TeamAsync();
        var record = await RunToolAsync(team.Caregiver, team.PatientId, "record_care", CareInput("hygiene", taskId));
        var input = new { recordId = record.Json["id"]!.GetValue<string>(), reason = "Dormia" };

        var family = await RunToolAsync(team.Family, team.PatientId, "add_delay_reason", input);
        var outsider = await RunToolAsync(other.Owner, other.PatientId, "add_delay_reason", input);
        var owner = await RunToolAsync(team.Owner, team.PatientId, "add_delay_reason", input);
        var search = await RunToolAsync(
            team.Family, team.PatientId, "search_knowledge", new { query = "por que dormiu" });

        Assert.True(family.IsError);
        Assert.True(outsider.IsError);
        Assert.False(owner.IsError, owner.Result);
        var found = Assert.Single(search.Json["trechos"]!.AsArray())!;
        Assert.Equal(("registro", "Carla"), (Text(found, "origem"), Text(found, "quem")));
    }

    [Fact]
    public async Task Qualquer_membro_cria_tarefa_de_um_dia_registra_nela_e_desfaz()
    {
        var team = await TeamAsync();
        var input = new { type = "hydration", name = "Dar água", date = "", time = "16:00", note = "" };

        var run = await RunToolAsync(team.Family, team.PatientId, "add_task", input);

        Assert.False(run.IsError, run.Result);
        var card = Assert.Single(run.Reply["saved"]!.AsArray())!;
        Assert.Equal(("record", "Dar água"), (Text(card, "kind"), Text(card, "title")));
        Assert.Contains("16:00", Text(card, "detail"));
        var taskId = $"{run.Json["id"]}|{Day}|16:00";
        Assert.Equal("pending", Text(await TodayTaskAsync(team.Owner, team.PatientId, taskId), "status"));
        var done = await RunToolAsync(
            team.Family, team.PatientId, "record_care", CareInput("hydration", taskId));
        Assert.False(done.IsError, done.Result);
        await AssertErrorAsync(
            await UndoMessageAsync(team.Family, team.PatientId, Id(run.Reply)), HttpStatusCode.Conflict, "conflict");
        await ReadAsync(await UndoMessageAsync(team.Family, team.PatientId, Id(done.Reply)));

        await ReadAsync(await UndoMessageAsync(team.Family, team.PatientId, Id(run.Reply)));

        var after = await GetAsync(team.Owner, Route(team.PatientId, $"tasks?date={Day}"));
        Assert.Empty(after.AsArray());
    }

    [Fact]
    public async Task Observacao_na_passagem_exige_turno_e_so_se_desfaz_com_ele_em_andamento()
    {
        var team = await TeamAsync();
        var outside = await RunToolAsync(
            team.Caregiver, team.PatientId, "add_handoff_note", new { text = "Dor no joelho" });
        var shift = await ReadAsync(await StartShiftAsync(team.Caregiver, team.PatientId, NewStart()));

        var run = await RunToolAsync(
            team.Caregiver, team.PatientId, "add_handoff_note", new { text = "Dor no joelho" });

        Assert.True(outside.IsError);
        var card = Assert.Single(run.Reply["saved"]!.AsArray())!;
        Assert.Equal(
            ("handoffNote", "Observação na passagem", "Dor no joelho"),
            (Text(card, "kind"), Text(card, "title"), Text(card, "detail")));
        await ReadAsync(await EndShiftAsync(team.Caregiver, team.PatientId, shift, NewEnd("Tudo bem")));
        await AssertErrorAsync(
            await UndoMessageAsync(team.Caregiver, team.PatientId, Id(run.Reply)),
            HttpStatusCode.Conflict, "shift_not_active");
        await UsingDatabaseAsync(async database =>
            Assert.Null(Assert.Single(await database.HandoffNotes.ToListAsync(Cancellation)).DeletedAt));
    }

    /// <summary>Uma tarefa das 12:00 sem registro, visto às 14:00.</summary>
    private async Task<(Team Team, string TaskId)> LateTaskAsync()
    {
        _clock.Now = Local(1, 11).ToUniversalTime();
        var team = await TeamAsync();
        var routine = NewRoutine("hygiene");
        routine["timing"]!["time"] = "12:00";
        var item = await AddItemAsync(team.Owner, team.PatientId, "routines", routine);
        _clock.Now = Local(1, 14).ToUniversalTime();
        foreach (var (client, email) in _accounts)
        {
            await SignInAsync(client, email);
        }

        return (team, $"{item["id"]}|{Day}|12:00");
    }
}
