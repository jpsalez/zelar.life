using System.Text.Json;
using System.Text.Json.Nodes;
using Zelar.Api.Modules.Assistant;
using Zelar.Api.Modules.Reports;

namespace Zelar.Tests;

public class ReportPromptTests
{
    /// <summary>Um relatório médico em que o primeiro registro é item e o segundo, ponto fora da faixa.</summary>
    private static Report ReportWith(int records)
    {
        var at = new DateTimeOffset(2030, 1, 2, 12, 0, 0, TimeSpan.Zero);
        SourceRecord[] sources =
        [
            .. Enumerable.Range(0, records)
                .Select(index => new SourceRecord(Guid.NewGuid(), at.AddHours(index), "Ana", $"Registro {index}")),
        ];
        var block = new ReportBlock("vitals", "Sinais vitais")
        {
            Facts = [new("Medidas", $"{records}", [.. sources.Select(source => source.Id)])],
            Items = [new(at, "Item", "Ana", [sources[0].Id])],
            Charts =
            [
                new("glucose", "Glicemia", null,
                [
                    new(at, 300, true, [sources[1].Id]),
                    new(at, 100, false, [sources[2].Id]),
                ]),
            ],
        };
        return new()
        {
            PatientId = Guid.NewGuid(),
            Type = ReportType.Doctor,
            From = new(2030, 1, 2),
            To = new(2030, 3, 30),
            CreatedByUserId = Guid.NewGuid(),
            ByResponsible = true,
            CreatedAt = at,
            ExpiresAt = at.AddMonths(12),
            Header = new("Maria", 87, [], []),
            Blocks = [block],
            Sources = sources,
            WithoutAi = true,
            Incomplete = false,
        };
    }

    private static JsonNode Message(ReportPrompt prompt)
    {
        var request = JsonNode.Parse(JsonSerializer.Serialize(prompt.Request.RawBodyData))!;
        return JsonNode.Parse(request["messages"]![0]!["content"]!.GetValue<string>())!;
    }

    [Theory]
    [InlineData(ReportPrompt.MaxRecords, ReportPrompt.MaxRecords)]
    [InlineData(ReportPrompt.MaxRecords + 1, 2)]
    public void C9_3_Periodo_grande_manda_so_os_itens_e_os_fora_da_faixa(int records, int expected)
    {
        var report = ReportWith(records);

        var prompt = ReportPrompt.Build(new AiOptions(), report, "America/Sao_Paulo");

        var message = Message(prompt);
        Assert.Equal(expected, message["registros"]!.AsArray().Count);
        Assert.Equal(expected + 1, prompt.Sent.Count);
        var section = message["secoes"]![0]!;
        Assert.Equal("f1", section["fatos"]![0]!["id"]!.GetValue<string>());
        Assert.Equal("""["r2"]""", section["foraDaFaixa"]!.ToJsonString());
        Assert.Equal(records, prompt.Sent["f1"].Sources.Length);
    }
}
