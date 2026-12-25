using System.Text.Json.Nodes;

namespace Zelar.Tests;

/// <summary>"Sugerir ao responsável": a dúvida nasce do cartão sem permissão do assistente.</summary>
public sealed partial class PatientTests
{
    [Fact]
    public async Task Duvida_enviada_do_cartao_sem_permissao_marca_so_esse_cartao_como_enviado()
    {
        var team = await TeamAsync();
        var card = await ProposeAsync(team.Caregiver, team.PatientId, "propose_plan_change", PlanInput("create"));
        var untouched = await ProposeAsync(team.Family, team.PatientId, "propose_plan_change", PlanInput("create"));

        foreach (var id in new[] { Id(card), Id(untouched) })
        {
            var question = new JsonObject { ["id"] = id, ["text"] = Ask };
            await ReadAsync(await PostQuestionAsync(team.Caregiver, team.PatientId, question));
        }

        Assert.Equal("sent", Text(await CardAsync(team.Caregiver, team.PatientId, card), "resolved"));
        Assert.Null((await CardAsync(team.Family, team.PatientId, untouched))["resolved"]);
    }

    private static async Task<JsonNode> CardAsync(HttpClient client, Guid patientId, JsonNode card) =>
        (await ConversationAsync(client, patientId))["messages"]!.AsArray().Single(message => Id(message!) == Id(card))!;
}
