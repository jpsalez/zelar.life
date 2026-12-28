using System.Globalization;
using System.Runtime.CompilerServices;
using System.Text.Json;
using Anthropic.Models.Beta.Messages;
using Zelar.Api.Common;
using Zelar.Api.Modules.Assistant;
using Zelar.Api.Modules.Assistant.Tools;

namespace Zelar.Api.Modules.Reports;

/// <summary>Um registro ou fato como foi ao modelo, sob um id curto.</summary>
/// <param name="Sources">Os ids reais, que o modelo não vê.</param>
public record SentItem(Guid[] Sources, string Text, DateOnly? Date = null, TimeOnly? Time = null);

/// <summary>
/// O pedido das frases. Leva só o que o relatório já cita (do paciente, do período, do tipo e visível a quem gera) e
/// os fatos calculados; texto livre vai como valor de campo JSON, nunca na instrução.
/// </summary>
public record ReportPrompt(
    MessageCreateParams Request, string[] Sections, IReadOnlyDictionary<string, SentItem> Sent)
{
    // Estas seções são escritas por pessoas ou citadas pelo código.
    private static readonly string[] WithoutText = ["questions", FamilySections.SensitiveKey];

    /// <summary>
    /// Acima disto vão só os fatos, os registros citados nos itens e os pontos fora da faixa: 600 já são uns 20 mil
    /// tokens.
    /// </summary>
    public const int MaxRecords = 600;

    public static ReportPrompt Build(AiOptions options, Report report, string timeZone)
    {
        var zone = TimeZoneInfo.FindSystemTimeZoneById(timeZone);
        var sent = new Dictionary<string, SentItem>();
        var shortIds = new Dictionary<Guid, string>();
        var essential = report.Sources.Length > MaxRecords ? Essential(report.Blocks) : null;
        var selected = report.Sources.Where(source => essential?.Contains(source.Id) ?? true);
        var records = selected.Select((source, index) =>
        {
            var id = shortIds[source.Id] = $"r{index + 1}";
            var at = TimeZoneInfo.ConvertTime(source.At, zone);
            var item = sent[id] = new SentItem(
                [source.Id], source.Description, DateOnly.FromDateTime(at.DateTime),
                TimeOnly.FromDateTime(at.DateTime));
            return new
            {
                id,
                data = item.Date!.Value.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                hora = item.Time!.Value.ToString("HH:mm", CultureInfo.InvariantCulture),
                // Só o relatório de ocorrências diz quem registrou.
                autor = report.Type == ReportType.Incidents ? source.By : null,
                texto = source.Description,
            };
        }).ToArray();
        var blocks = report.Blocks.Where(block => !WithoutText.Contains(block.Key)).ToArray();
        var factCount = new StrongBox<int>();
        var message = new
        {
            periodo = new { de = report.From, ate = report.To },
            paciente = new
            {
                idade = report.Header.Age,
                condicoes = report.Header.Conditions,
                alergias = report.Header.Allergies,
            },
            registros = records,
            secoes = blocks.Select(block => Section(block, shortIds, sent, factCount)).ToArray(),
        };
        string[] sections = [.. blocks.Select(block => block.Key)];
        return new(
            Params(options, report.Type, sections, JsonSerializer.Serialize(message, ModelRequest.Readable)),
            sections, sent);
    }

    private static HashSet<Guid> Essential(ReportBlock[] blocks) =>
    [
        .. blocks.SelectMany(block => block.Items).SelectMany(item => item.Sources),
        .. blocks.SelectMany(block => block.Charts).SelectMany(chart => chart.Points)
            .Where(point => point.OutOfRange).SelectMany(point => point.Sources),
    ];

    private static object Section(
        ReportBlock block, Dictionary<Guid, string> shortIds, Dictionary<string, SentItem> sent,
        StrongBox<int> factCount)
    {
        var facts = block.Facts.Select(fact =>
        {
            var id = $"f{++factCount.Value}";
            sent[id] = new SentItem(fact.Sources, $"{fact.Label}\n{fact.Value}");
            return new { id, rotulo = fact.Label, valor = fact.Value };
        }).ToArray();
        // Acima do teto, nem todo registro citado foi enviado.
        string[] Short(IEnumerable<Guid> ids) =>
            [.. ids.Where(shortIds.ContainsKey).Select(id => shortIds[id])];
        var points = block.Charts.SelectMany(chart => chart.Points).ToArray();
        Guid[] cited =
        [
            .. block.Facts.SelectMany(fact => fact.Sources),
            .. block.Items.SelectMany(item => item.Sources),
            .. points.SelectMany(point => point.Sources),
        ];
        var outOfRange = points.Where(point => point.OutOfRange).SelectMany(point => point.Sources).ToArray();
        return new
        {
            key = block.Key,
            titulo = block.Title,
            fatos = facts,
            registros = Short(cited.Distinct()),
            foraDaFaixa = outOfRange.Length > 0 ? Short(outOfRange) : null,
        };
    }

    private static MessageCreateParams Params(
        AiOptions options, ReportType type, string[] sections, string message) => new()
        {
            Model = options.ReportModel,
            MaxTokens = ModelRequest.MaxTokens,
            Betas = ["server-side-fallback-2026-07-01"],
            Fallbacks = new Default(),
            OutputConfig = new BetaOutputConfig
            {
                Effort = options.Effort,
                Format = new BetaJsonOutputFormat { Schema = Schema(sections) },
            },
            System = new List<BetaTextBlockParam>
            {
                new() { Text = ReportKnowledge.For(type), CacheControl = new BetaCacheControlEphemeral() },
            },
            Messages = [new BetaUserMessageParam { Content = message }],
        };

    private static Dictionary<string, JsonElement> Schema(string[] sections)
    {
        var sentence = Object(new
        {
            text = new { type = "string" },
            sources = new { type = "array", items = new { type = "string" } },
        }, "text", "sources");
        var section = Object(new
        {
            key = new Dictionary<string, object> { ["type"] = "string", ["enum"] = sections },
            sentences = new { type = "array", items = sentence },
        }, "key", "sentences");
        return Object(new { sections = new { type = "array", items = section } }, "sections")
            .ToDictionary(entry => entry.Key, entry => ToolInput.Schema(entry.Value));
    }

    private static Dictionary<string, object> Object(object properties, params string[] required) => new()
    {
        ["type"] = "object",
        ["properties"] = properties,
        ["required"] = required,
        ["additionalProperties"] = false,
    };
}
