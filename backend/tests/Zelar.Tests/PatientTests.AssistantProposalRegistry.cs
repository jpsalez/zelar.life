using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Zelar.Api.Modules.Assistant;

namespace Zelar.Tests;

/// <summary>Vale para toda ferramenta de nível 3 registrada, inclusive as que ainda vão existir (contrato 8).</summary>
public sealed partial class PatientTests
{
    [Fact]
    public async Task C8_3_Nenhuma_ferramenta_de_proposta_grava_antes_da_confirmacao()
    {
        var team = await TeamAsync();
        var item = await AddItemAsync(team.Owner, team.PatientId, "medications", NewMedication());
        var supply = await ReadAsync(await PostSupplyAsync(team.Owner, team.PatientId, NewSupply()));
        // Três dias com registro, para o relatório não sair recusado por falta deles.
        foreach (var at in new[] { _clock.Now.AddDays(-2), _clock.Now.AddDays(-1), _clock.Now })
        {
            await ReadAsync(await PostRecordAsync(team.Owner, team.PatientId, NewRecord(at: at)));
        }

        // Uma entrada válida de cada uma: ferramenta de proposta nova sem a sua aqui reprova o teste.
        var inputs = new Dictionary<string, object>
        {
            ["propose_access_change"] = AccessInput("invite"),
            ["propose_memory_change"] = new { newText = "Gosta de chá." },
            ["propose_message"] = MessageInput("question", "a fralda ta acabando", "A fralda está acabando."),
            ["propose_report"] = new { type = "family", from = "2029-12-30", to = "2030-01-01" },
            ["propose_plan_change"] = PlanInput("update", item["id"]!.GetValue<string>(), new { strength = "100 mg" }),
            ["propose_schedule_change"] = ScheduleInput("assign", memberId: team.CaregiverId.ToString(), day: 3),
            ["propose_supply_removal"] = new { itemId = Id(supply) },
        };
        using var scope = _api.Services.CreateScope();
        var proposals = scope.ServiceProvider.GetServices<IAssistantTool>()
            .Where(tool => tool is ProposalTool || tool.Name.StartsWith("propose_", StringComparison.Ordinal))
            .Select(tool => tool.Name)
            .ToList();
        Assert.NotEmpty(proposals);

        foreach (var tool in proposals)
        {
            Assert.True(inputs.TryGetValue(tool, out var input), $"Falta a entrada válida de {tool}.");
            var before = await DomainStateAsync();

            var card = await ProposeAsync(team.Owner, team.PatientId, tool, input);

            Assert.Contains(Text(card, "kind"), new[] { "confirm", "rewrite" });
            Assert.Equal(before, await DomainStateAsync());
            await ReadAsync(await ConfirmProposalAsync(team.Owner, team.PatientId, card));
            // O rastro e o aviso saem mesmo que nada seja gravado.
            Assert.NotEmpty((await ChangedSinceAsync(before)).Except(Notices));
            // O limite diário dos testes é baixo, e cada volta é uma mensagem.
            await UsingDatabaseAsync(database => database.AssistantTurns.ExecuteDeleteAsync(Cancellation));
        }
    }
}
