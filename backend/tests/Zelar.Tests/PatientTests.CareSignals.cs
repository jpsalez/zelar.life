using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using Zelar.Api.Modules.Inbox;

namespace Zelar.Tests;

/// <summary>A mesma medicação ou refeição não feita 3 vezes em 7 dias (contrato 8, sinais).</summary>
public sealed partial class PatientTests
{
    [Fact]
    public async Task C8_Sinais_3_em_7_dias_avisa_o_responsavel_uma_vez()
    {
        var (team, itemId) = await MedicationTeamAsync();
        await MissAsync(team, itemId, day: 1);
        await MissAsync(team, itemId, day: 2);
        Assert.Empty(await SignalsAsync());

        var third = await MissAsync(team, itemId, day: 7);
        await MissAsync(team, itemId, day: 7, time: "08:00");
        await ReadAsync(await PostRecordAsync(team.Owner, team.PatientId, third.Draft));

        var signal = Assert.Single(await SignalsAsync());
        Assert.Equal(CareSignalKind.MedicationMissed, signal.Kind);
        Assert.Equal(new DateOnly(2030, 1, 7), signal.WindowEnd);
        // A quarta dose entra na base do mesmo sinal, sem outro aviso.
        Assert.Equal(4, signal.Evidence.Length);
        var notice = Assert.Single(await InboxAsync(team.Owner), item => Text(item, "kind") == "care_signal");
        Assert.Equal("Medicação não dada várias vezes", Text(notice, "title"));
        Assert.Equal("Losartana 50 mg: não dada 3 vezes em 7 dias", Text(notice, "detail"));
        Assert.True(notice["pending"]!.GetValue<bool>());
        Assert.DoesNotContain("care_signal", await NoticeKindsAsync(team.Caregiver));
        Assert.DoesNotContain("care_signal", await NoticeKindsAsync(team.Family));
    }

    [Fact]
    public async Task C8_Sinais_8_dias_nao_sao_7_e_nao_observado_e_feito_nao_contam()
    {
        var (team, itemId) = await MedicationTeamAsync();
        await MissAsync(team, itemId, day: 1);
        await MissAsync(team, itemId, day: 2);
        await MissAsync(team, itemId, day: 3, status: "notObserved");
        await MissAsync(team, itemId, day: 4, status: "partial");
        await MissAsync(team, itemId, day: 8);

        Assert.Empty(await SignalsAsync());
    }

    [Fact]
    public async Task C8_Sinais_a_dose_registrada_duas_vezes_conta_uma()
    {
        var (team, itemId) = await MedicationTeamAsync();
        await MissAsync(team, itemId, day: 1);
        await MissAsync(team, itemId, day: 2);
        var again = await DoseOfAsync(team, itemId, 2, "20:00", "notDone");
        again["confirmDuplicate"] = true;
        await ReadAsync(await PostRecordAsync(team.Owner, team.PatientId, again));

        Assert.Empty(await SignalsAsync());

        await MissAsync(team, itemId, day: 3);
        Assert.Equal(4, Assert.Single(await SignalsAsync()).Evidence.Length);
    }

    [Fact]
    public async Task C8_Sinais_registro_fora_de_ordem_completa_a_janela_seguinte()
    {
        var (team, itemId) = await MedicationTeamAsync();
        foreach (var day in new[] { 1, 2, 3, 6, 10 })
        {
            await MissAsync(team, itemId, day);
        }

        Assert.Single(await SignalsAsync());

        // O do dia 5 chega no dia 10, pela fila ou retroativo.
        var late = await DoseOfAsync(team, itemId, 10, "20:00", "notDone");
        late["taskId"] = $"{itemId}|2030-01-05|20:00";
        await ReadAsync(await PostRecordAsync(team.Owner, team.PatientId, late));

        Assert.Equal(
            [new DateOnly(2030, 1, 3), new DateOnly(2030, 1, 10)],
            (await SignalsAsync()).Select(signal => signal.WindowEnd).Order());
    }

    [Fact]
    public async Task C8_Sinais_desfazer_ou_corrigir_o_terceiro_tira_o_sinal()
    {
        var (team, itemId) = await MedicationTeamAsync();
        await MissAsync(team, itemId, day: 1);
        await MissAsync(team, itemId, day: 2);
        var third = await MissAsync(team, itemId, day: 3);

        await UndoRecordAsync(team.Owner, team.PatientId, third.Record, _clock.Now);

        Assert.Empty(await SignalsAsync());
        Assert.DoesNotContain("care_signal", await NoticeKindsAsync(team.Owner));

        var redone = await MissAsync(team, itemId, day: 3);
        Assert.Single(await SignalsAsync());
        await ReadAsync(await PutRecordAsync(
            team.Owner, team.PatientId, redone.Record, NewChange(redone.Record)));

        Assert.Empty(await SignalsAsync());
    }

    [Fact]
    public async Task C8_Sinais_corrigir_para_nao_feito_completa_os_tres()
    {
        var (team, itemId) = await MedicationTeamAsync();
        await MissAsync(team, itemId, day: 1);
        await MissAsync(team, itemId, day: 2);
        var done = await MissAsync(team, itemId, day: 3, status: "done");
        var change = NewChange(done.Record);
        change["status"] = "notDone";

        await ReadAsync(await PutRecordAsync(team.Owner, team.PatientId, done.Record, change));

        Assert.Single(await SignalsAsync());
    }

    [Fact]
    public async Task C8_Sinais_o_decidido_fica_e_a_janela_seguinte_avisa_de_novo()
    {
        var (team, itemId) = await MedicationTeamAsync();
        await MissAsync(team, itemId, day: 1);
        await MissAsync(team, itemId, day: 2);
        var third = await MissAsync(team, itemId, day: 3);
        var notice = Assert.Single(await InboxAsync(team.Owner), item => Text(item, "kind") == "care_signal");
        await ActAsync(team.Owner, notice, "dismiss");

        await UndoRecordAsync(team.Owner, team.PatientId, third.Record, _clock.Now);
        foreach (var day in new[] { 3, 4, 5 })
        {
            await MissAsync(team, itemId, day);
        }

        Assert.Single(await SignalsAsync());

        foreach (var day in new[] { 10, 11, 12 })
        {
            await MissAsync(team, itemId, day);
        }

        Assert.Equal(2, (await SignalsAsync()).Length);
    }

    [Fact]
    public async Task C8_Sinais_cada_refeicao_conta_a_sua()
    {
        var team = await TeamAsync();
        var lunch = await AddMealAsync(team, "12:00");
        var dinner = await AddMealAsync(team, "19:00");

        await MissMealAsync(team, lunch, day: 2, "12:00");
        await MissMealAsync(team, lunch, day: 3, "12:00");
        await MissMealAsync(team, dinner, day: 4, "19:00");
        Assert.Empty(await SignalsAsync());
        await MissMealAsync(team, lunch, day: 4, "12:00");

        var signal = Assert.Single(await SignalsAsync());
        Assert.Equal(CareSignalKind.MealMissed, signal.Kind);
        Assert.Equal($"{lunch}@12:00", signal.SubjectKey);
    }

    private async Task<(Team Team, string ItemId)> MedicationTeamAsync()
    {
        var team = await TeamAsync();
        var item = await AddItemAsync(team.Owner, team.PatientId, "medications", NewMedication());
        return (team, Text(item, "id"));
    }

    private static async Task<string> AddMealAsync(Team team, string time)
    {
        var routine = NewRoutine("meal");
        routine["timing"] = JsonNode.Parse($$"""{"kind": "fixed", "time": "{{time}}"}""");
        return Text(await AddItemAsync(team.Owner, team.PatientId, "routines", routine), "id");
    }

    /// <summary>O relógio vai para as 23h do dia de janeiro de 2030, no fuso do paciente.</summary>
    private async Task GoToDayAsync(Team team, int day)
    {
        _clock.Now = new DateTimeOffset(2030, 1, day + 1, 2, 0, 0, TimeSpan.Zero);
        foreach (var client in new[] { team.Owner, team.Caregiver, team.Family })
        {
            await SignInAsync(client, _accounts.Single(account => account.Client == client).Email);
        }
    }

    private async Task<JsonObject> DoseOfAsync(Team team, string itemId, int day, string time, string status)
    {
        await GoToDayAsync(team, day);
        var draft = NewDose($"{itemId}|2030-01-{day:00}|{time}", status);
        draft["reason"] = "Recusou";
        return draft;
    }

    private async Task<(JsonObject Draft, JsonNode Record)> MissAsync(
        Team team, string itemId, int day, string time = "20:00", string status = "notDone")
    {
        var draft = await DoseOfAsync(team, itemId, day, time, status);
        return (draft, await ReadAsync(await PostRecordAsync(team.Owner, team.PatientId, draft)));
    }

    private async Task MissMealAsync(Team team, string itemId, int day, string time)
    {
        var draft = await DoseOfAsync(team, itemId, day, time, "notDone");
        draft["data"] = JsonNode.Parse("""{"type": "meal", "food": "", "accepted": "all", "fluidsMl": 0}""");
        await ReadAsync(await PostRecordAsync(team.Caregiver, team.PatientId, draft));
    }

    private async Task<CareSignal[]> SignalsAsync()
    {
        CareSignal[] signals = [];
        await UsingDatabaseAsync(async database =>
            signals = await database.CareSignals.ToArrayAsync(Cancellation));
        return signals;
    }
}
