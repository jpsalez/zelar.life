using Microsoft.EntityFrameworkCore;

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
}
