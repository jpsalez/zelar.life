using Microsoft.EntityFrameworkCore;
using Zelar.Api.Modules.Assistant;

namespace Zelar.Tests;

/// <summary>Propostas sobre itens do plano que ainda não começaram ou estão suspensos.</summary>
public sealed partial class PatientTests
{
    [Theory]
    [InlineData("update")]
    [InlineData("suspend")]
    public async Task C2_3_Mudar_sem_data_nao_adianta_o_inicio(string operation)
    {
        var team = await TeamAsync();
        var start = _clock.Now.AddDays(7);
        var item = await AddItemAsync(team.Owner, team.PatientId, "medications", NewMedication(), start);

        var card = await ProposeAndConfirmAsync(
            team, "propose_plan_change",
            PlanInput(operation, item["id"]!.GetValue<string>(), new { amount = "2" }, "Pausa"));

        var after = Text(card["change"]!, "after");
        Assert.Contains("a partir de 08/01 às 23:00", after);
        Assert.DoesNotContain("cancela", after);
        await UsingDatabaseAsync(async database =>
        {
            var version = await database.PlanItemVersions.SingleAsync(
                entity => entity.SupersededAt == null, Cancellation);
            Assert.Equal(start, version.EffectiveFrom);
            Assert.Contains(operation == "update" ? "\"amount\": 2" : "\"amount\": 1", version.Data);
        });
    }

    [Fact]
    public async Task C2_3_Mudar_item_suspenso_diz_que_continua_suspenso()
    {
        var team = await TeamAsync();
        var item = await AddItemAsync(team.Owner, team.PatientId, "medications", NewMedication());
        var suspended = await ReadAsync(
            await SuspendAsync(team.Owner, team.PatientId, "medications", item, "Pausa"));

        var card = await ProposeAsync(
            team.Owner, team.PatientId, "propose_plan_change",
            PlanInput("update", suspended["id"]!.GetValue<string>(), new { amount = "2" }));

        Assert.Contains("continua suspenso", Text(card["change"]!, "after"));
    }

    [Theory]
    [InlineData("everyHours", "7,5")]
    [InlineData("maxPerDay", "2,9")]
    [InlineData("weekdays", "1.5")]
    [InlineData("everyNDays", "2,5")]
    [InlineData("lateToleranceMinutes", "30,5")]
    public async Task C8_2_Numero_quebrado_onde_cabe_inteiro_nao_e_arredondado(string field, string value)
    {
        var team = await TeamAsync();
        var item = await AddItemAsync(team.Owner, team.PatientId, "medications", NewMedication());
        var fields = new Dictionary<string, string> { [field] = value };

        var reply = await ProposeAsync(
            team.Owner, team.PatientId, "propose_plan_change",
            PlanInput("update", item["id"]!.GetValue<string>(), fields));

        Assert.Null(reply["change"]);
        Assert.Contains("Confira os números.", _model.Requests[^1].ToJsonString(ModelRequest.Readable));
        await UsingDatabaseAsync(async database =>
            Assert.Empty(await database.PendingActions.ToListAsync(Cancellation)));
    }

    [Theory]
    [InlineData("times", "08:00", "asNeededReason", "se dor")]
    [InlineData("everyHours", "8", "asNeededReason", "dor")]
    [InlineData("startsAt", "08:00", "maxPerDay", "3")]
    [InlineData("times", "08:00", "minIntervalHours", "8")]
    public async Task C8_2_Horario_certo_e_se_necessario_juntos_nao_viram_proposta(
        string time, string timeValue, string asNeeded, string asNeededValue)
    {
        var team = await TeamAsync();
        var item = await AddItemAsync(team.Owner, team.PatientId, "medications", NewMedication());
        var fields = new Dictionary<string, string> { [time] = timeValue, [asNeeded] = asNeededValue };

        var reply = await ProposeAsync(
            team.Owner, team.PatientId, "propose_plan_change",
            PlanInput("update", item["id"]!.GetValue<string>(), fields));

        Assert.Null(reply["change"]);
        Assert.Contains("não os dois", _model.Requests[^1].ToJsonString(ModelRequest.Readable));
        await UsingDatabaseAsync(async database =>
            Assert.Empty(await database.PendingActions.ToListAsync(Cancellation)));
    }

    [Fact]
    public async Task C2_8_Troca_de_horario_certo_para_se_necessario_e_de_volta_aparece_no_cartao()
    {
        var team = await TeamAsync();
        var item = await AddItemAsync(team.Owner, team.PatientId, "medications", NewMedication());
        var id = item["id"]!.GetValue<string>();

        var toAsNeeded = await ProposeAndConfirmAsync(
            team, "propose_plan_change",
            PlanInput("update", id, new { asNeededReason = "Dor", minIntervalHours = "8", maxPerDay = "3" }));
        var toFixed = await ProposeAndConfirmAsync(
            team, "propose_plan_change", PlanInput("update", id, new { times = "09:00" }));

        Assert.Contains("às 08:00 e 20:00", Text(toAsNeeded["change"]!, "before"));
        Assert.Contains("se dor, no mínimo 8 horas entre doses", Text(toAsNeeded["change"]!, "after"));
        Assert.Contains("se dor", Text(toFixed["change"]!, "before"));
        Assert.Contains("às 09:00", Text(toFixed["change"]!, "after"));
    }
}
