using System.Text.Json.Nodes;
using Zelar.Api.Modules.Team;

namespace Zelar.Tests;

/// <summary>As regras de registro e de dose pelo assistente: na dúvida, pergunta e não grava.</summary>
public sealed partial class PatientTests
{
    [Fact]
    public async Task C8_P2_Dose_diferente_pergunta_e_remedio_so_o_do_plano()
    {
        BeforeTheEveningDose();
        var team = await TeamAsync();
        var taskId = await MedicationTaskAsync(team.Owner, team.PatientId);

        var wrong = await RunToolAsync(
            team.Caregiver, team.PatientId, "record_care", CareInput("medication", taskId, statedDose: "100 mg"));
        var loose = await RunToolAsync(team.Caregiver, team.PatientId, "record_care", CareInput("medication"));

        Assert.True(wrong.IsError);
        Assert.Contains("Losartana 50 mg", wrong.Result);
        Assert.True(loose.IsError);
        Assert.Contains("taskId", loose.Result);
        Assert.Null(wrong.Reply["saved"]);
        Assert.Equal(0, await CountRecordsAsync());
    }

    [Fact]
    public async Task Dose_suspensa_ou_ja_registrada_volta_como_erro()
    {
        BeforeTheEveningDose();
        var team = await TeamAsync();
        var item = await AddItemAsync(team.Owner, team.PatientId, "medications", NewMedication());
        var taskId = $"{item["id"]}|{Day}|20:00";
        await ReadAsync(await PostRecordAsync(team.Owner, team.PatientId, NewDose(taskId)));

        var twice = await RunToolAsync(team.Caregiver, team.PatientId, "record_care", CareInput("medication", taskId));
        await ReadAsync(await SuspendAsync(team.Owner, team.PatientId, "medications", item, "Pausa"));
        var suspended = await RunToolAsync(
            team.Caregiver, team.PatientId, "record_care", CareInput("medication", taskId));

        Assert.Equal((true, "Esta dose já foi registrada."), (twice.IsError, twice.Result));
        Assert.True(suspended.IsError);
        Assert.Contains("não está ativo", suspended.Result);
        Assert.Equal(1, await CountRecordsAsync());
    }

    [Fact]
    public async Task C3_4_Fora_do_turno_e_registrado_por_familiar()
    {
        var team = await TeamAsync();

        var run = await RunToolAsync(
            team.Family, team.PatientId, "record_care",
            CareInput("meal", data: new { meal = new { food = "Sopa", accepted = "half" } }));

        var card = Assert.Single(run.Reply["saved"]!.AsArray())!;
        Assert.Equal(("Refeição", "byFamily"), (Text(card, "title"), Text(card, "mark")));
        foreach (var part in new[] { "Sopa, comeu metade", "fora do turno", "registrado por familiar" })
        {
            Assert.Contains(part, Text(card, "detail"));
        }
    }

    [Fact]
    public async Task C3_6_Retroativo_motivo_e_hora_futura_valem_no_assistente()
    {
        var team = await TeamAsync();
        var old = CareInput("hygiene", at: "2029-12-31 10:00");

        var refused = await RunToolAsync(team.Caregiver, team.PatientId, "record_care", old);
        var future = await RunToolAsync(
            team.Caregiver, team.PatientId, "record_care", CareInput("hygiene", at: "2030-01-01 23:30"));
        var reasonless = await RunToolAsync(
            team.Caregiver, team.PatientId, "record_care", CareInput("hygiene", status: "notDone"));
        var allowed = await RunToolAsync(team.Owner, team.PatientId, "record_care", old);

        Assert.Contains("só o responsável", refused.Result);
        Assert.Contains("futuro", future.Result);
        Assert.Contains("motivo", reasonless.Result);
        Assert.False(allowed.IsError, allowed.Result);
        Assert.Equal(1, await CountRecordsAsync());
    }

    [Fact]
    public async Task Dado_que_falta_volta_como_pergunta()
    {
        var team = await TeamAsync();

        var run = await RunToolAsync(team.Caregiver, team.PatientId, "record_care", CareInput("incident"));

        Assert.True(run.IsError);
        Assert.Contains("Pergunte à pessoa", run.Result);
    }

    [Theory]
    [InlineData("meal", "{}", "quanto da refeição")]
    [InlineData("meal", """{"meal": {"food": "Sopa", "accepted": ""}}""", "quanto da refeição")]
    [InlineData("bath", "{}", "como foi o banho")]
    [InlineData("vitals", "{}", "o valor medido")]
    [InlineData("sleep", """{"sleep": {"hours": "7", "wakeUps": ""}}""", "quantas vezes acordou")]
    [InlineData("sleep", "{}", "quantas horas")]
    [InlineData("mood", "{}", "o humor")]
    public async Task C8_4_O_que_nao_foi_dito_volta_como_pergunta(string type, string data, string asked)
    {
        var team = await TeamAsync();

        var run = await RunToolAsync(
            team.Caregiver, team.PatientId, "record_care", CareInput(type, data: JsonNode.Parse(data)));

        Assert.True(run.IsError, run.Result);
        Assert.Contains($"Pergunte à pessoa {asked}", run.Result);
        Assert.Equal(0, await CountRecordsAsync());
    }

    [Fact]
    public async Task Refeicao_nao_feita_nao_inventa_quanto_foi_aceito()
    {
        var team = await TeamAsync();

        var run = await RunToolAsync(
            team.Caregiver, team.PatientId, "record_care",
            CareInput("meal", status: "notDone", reason: "Sem fome"));

        Assert.False(run.IsError, run.Result);
        Assert.DoesNotContain("comeu", Text(run.Reply["saved"]![0]!, "detail"));
    }

    [Fact]
    public async Task Milhar_nos_numeros_do_registro()
    {
        var team = await TeamAsync();

        var run = await RunToolAsync(
            team.Caregiver, team.PatientId, "record_care",
            CareInput("meal", data: new { meal = new { accepted = "all", fluidsMl = "1.000" } }));

        Assert.Contains("1000 ml", Text(run.Reply["saved"]![0]!, "detail"));
    }

    [Theory]
    [InlineData("2030-01-02|20:00", "")]
    [InlineData("2029-12-30|20:00", "")]
    public async Task C3_5_Dose_de_outro_dia_nao_e_registrada_hoje(string day, string at)
    {
        BeforeTheEveningDose();
        var team = await TeamAsync();
        var item = await AddItemAsync(team.Owner, team.PatientId, "medications", NewMedication());

        var run = await RunToolAsync(
            team.Caregiver, team.PatientId, "record_care", CareInput("medication", $"{item["id"]}|{day}", at));

        Assert.True(run.IsError, run.Result);
        Assert.Contains("outro dia", run.Result);
        Assert.Equal(0, await CountRecordsAsync());
    }

    [Fact]
    public async Task Dose_de_perto_da_meia_noite_e_registrada_no_dia_vizinho()
    {
        var team = await TeamAsync();
        var medication = NewMedication();
        medication["schedule"] = JsonNode.Parse("""{"kind": "fixed", "times": ["00:00"]}""");
        var item = await AddItemAsync(team.Owner, team.PatientId, "medications", medication);

        var run = await RunToolAsync(
            team.Caregiver, team.PatientId, "record_care",
            CareInput("medication", $"{item["id"]}|2030-01-02|00:00"));

        Assert.False(run.IsError, run.Result);
    }
}
