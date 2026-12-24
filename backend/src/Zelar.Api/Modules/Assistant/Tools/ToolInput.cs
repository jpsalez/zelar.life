using System.Text.Json;
using Zelar.Api.Modules.Records;

namespace Zelar.Api.Modules.Assistant.Tools;

/// <summary>Os parâmetros das ferramentas: o esquema de cada um e a leitura do que o modelo mandou.</summary>
public static class ToolInput
{
    private const int MaxDays = 31;

    public static readonly JsonElement Date = Schema(new { type = "string", description = "Data AAAA-MM-DD." });

    public static JsonElement Schema(object schema) => JsonSerializer.SerializeToElement(schema);

    public static string Text(this ToolCall call, string name) =>
        call.Input.TryGetValue(name, out var value) && value.ValueKind == JsonValueKind.String
            ? value.GetString()!
            : throw RecordRules.Invalid();

    public static string[] Texts(this ToolCall call, string name) =>
        call.Input.TryGetValue(name, out var value) && value.ValueKind == JsonValueKind.Array
        && value.EnumerateArray().All(item => item.ValueKind == JsonValueKind.String)
            ? [.. value.EnumerateArray().Select(item => item.GetString()!)]
            : throw RecordRules.Invalid();

    public static DateOnly Day(this ToolCall call, string name) => RecordRules.ParseDate(call.Text(name));

    /// <summary>De <c>from</c> a <c>to</c>, os dois inclusive; o fim devolvido fica de fora.</summary>
    public static (DateOnly From, DateOnly End) Period(this ToolCall call)
    {
        var (from, to) = (call.Day("from"), call.Day("to"));
        return to >= from && to.DayNumber - from.DayNumber < MaxDays
            ? (from, to.AddDays(1))
            : throw RecordRules.Invalid($"Escolha um período de até {MaxDays} dias.");
    }
}
