using System.Text.Json.Nodes;

namespace Zelar.Tests;

/// <summary>O atraso das doses: quando sai, o que o registro faz com ele e quando vence.</summary>
public sealed partial class PatientTests
{
    [Fact]
    public async Task C3_3_Atraso_no_fim_da_tolerancia()
    {
        var team = await TeamAsync();
        await AddItemAsync(team.Owner, team.PatientId, "medications", NewMedication());
        await RunJobsAtAsync(Local(2, 8));
        await RunJobsAtAsync(Local(2, 9).AddMinutes(-1));
        Assert.Empty(await KindsOfAsync(team.Caregiver, "late_medication"));

        await RunJobsAtAsync(Local(2, 9));

        var late = Assert.Single(await KindsOfAsync(team.Caregiver, "late_medication"));
        Assert.True(late["pending"]!.GetValue<bool>());
        Assert.True(late["alert"]!.GetValue<bool>());
        Assert.Equal("[]", late["actions"]!.ToJsonString());
        Assert.Empty(await KindsOfAsync(team.Caregiver, "dose_reminder"));
        Assert.Empty(await KindsOfAsync(team.Owner, "late_medication"));

        await RunJobsAtAsync(Local(2, 9).AddMinutes(30));
        await RunJobsAsync();

        Assert.Single(await KindsOfAsync(team.Owner, "late_medication"));
        Assert.Single(await KindsOfAsync(team.Caregiver, "late_medication"));
    }

    [Fact]
    public async Task Dose_feita_com_atraso_e_desfeita_volta_a_pedir_acao()
    {
        var team = await TeamAsync();
        var taskId = await EveningTaskAsync(team);
        await RunJobsAtAsync(Local(2, 21));

        await AdvanceToAsync(Local(2, 21).AddMinutes(40));
        var record = await ReadAsync(await PostRecordAsync(team.Caregiver, team.PatientId, NewDose(taskId)));
        var done = await LateNoticeAsync(team.Caregiver, taskId);
        Assert.Equal("Feito com atraso (21:40)", Text(done, "outcome"));
        Assert.False(done["pending"]!.GetValue<bool>());

        Assert.True((await UndoRecordAsync(team.Caregiver, team.PatientId, record, _clock.Now)).IsSuccessStatusCode);
        await RunJobsAsync();

        var reopened = await LateNoticeAsync(team.Caregiver, taskId);
        Assert.True(reopened["pending"]!.GetValue<bool>());
        Assert.Null(reopened["outcome"]);
    }

    [Fact]
    public async Task Atraso_de_dose_que_atravessa_a_meia_noite()
    {
        var team = await TeamAsync();
        var medication = NewMedication();
        medication["schedule"] = JsonNode.Parse("""{"kind": "fixed", "times": ["23:30"]}""");
        await AddItemAsync(team.Owner, team.PatientId, "medications", medication);

        await RunJobsAtAsync(Local(3, 0).AddMinutes(30));

        var late = Assert.Single(await KindsOfAsync(team.Caregiver, "late_medication"));
        Assert.EndsWith("das 23:30", Text(late, "detail"));
        Assert.EndsWith("|2030-01-02|23:30", Text(late, "subjectId"));
    }

    [Fact]
    public async Task Servidor_parado_nao_despeja_avisos_velhos()
    {
        var team = await TeamAsync();
        await AddItemAsync(team.Owner, team.PatientId, "medications", NewMedication());

        await RunJobsAtAsync(Local(4, 12));

        Assert.Empty(await KindsOfAsync(team.Caregiver, "dose_reminder"));
        Assert.Equal(["2030-01-03|20:00", "2030-01-04|08:00"], await LateDosesAsync(team.Caregiver));
    }

    [Fact]
    public async Task Atraso_vale_para_o_servidor_que_voltou_horas_depois_e_vence_em_24h()
    {
        var team = await TeamAsync();
        await AddItemAsync(team.Owner, team.PatientId, "medications", NewMedication());
        await RunJobsAtAsync(Local(2, 7));

        await RunJobsAtAsync(Local(2, 11).AddMinutes(31));

        Assert.Equal(["2030-01-02|08:00"], await LateDosesAsync(team.Caregiver));
        Assert.Equal(["2030-01-02|08:00"], await LateDosesAsync(team.Owner));
        await RunJobsAtAsync(Local(3, 8).AddMinutes(-1));
        Assert.Contains("2030-01-02|08:00", await LateDosesAsync(team.Caregiver));

        await RunJobsAtAsync(Local(3, 8));
        await RunJobsAsync();

        Assert.DoesNotContain("2030-01-02|08:00", await LateDosesAsync(team.Caregiver));
    }

    [Fact]
    public async Task Atraso_corrigido_para_nao_feito_perde_o_desfecho()
    {
        var team = await TeamAsync();
        var taskId = await EveningTaskAsync(team);
        await RunJobsAtAsync(Local(2, 21));
        var record = await ReadAsync(await PostRecordAsync(team.Caregiver, team.PatientId, NewDose(taskId)));
        var change = NewChange(record);
        change["status"] = "notDone";
        change["reason"] = "Recusou";

        await ReadAsync(await PutRecordAsync(team.Caregiver, team.PatientId, record, change));

        Assert.DoesNotContain(
            await InboxAsync(team.Caregiver), item => Text(item, "subjectId") == taskId);
    }

    [Fact]
    public async Task Tres_atrasos_viram_um_grupo()
    {
        var team = await TeamAsync();
        foreach (var name in new[] { "Losartana", "Metformina", "Anlodipino" })
        {
            await AddItemAsync(team.Owner, team.PatientId, "medications", NewMedication(name));
        }

        await RunJobsAtAsync(Local(2, 9));

        var group = Assert.Single(await KindsOfAsync(team.Caregiver, "late_group"));
        Assert.Equal("3 itens atrasados", Text(group, "title"));
        Assert.Equal(3, group["children"]!.AsArray().Count);
    }

    /// <summary>Data e hora das doses com atraso na caixa, também as agrupadas.</summary>
    private static async Task<string[]> LateDosesAsync(HttpClient client) =>
    [
        .. (await InboxAsync(client))
            .SelectMany(item => item["children"] is JsonArray children ? [.. children.Select(child => child!)] : new[] { item })
            .Where(item => Text(item, "kind") == "late_medication")
            .Select(item => Text(item, "subjectId").Split('|', 2)[1])
            .Order(StringComparer.Ordinal),
    ];

    private static async Task<JsonNode> LateNoticeAsync(HttpClient client, string taskId) =>
        Assert.Single(await KindsOfAsync(client, "late_medication"), item => Text(item, "subjectId") == taskId);

    /// <summary>A dose das 20:00 de 2/1.</summary>
    private static async Task<string> EveningTaskAsync(Team team) =>
        $"{(await AddItemAsync(team.Owner, team.PatientId, "medications", NewMedication()))["id"]}|2030-01-02|20:00";
}
