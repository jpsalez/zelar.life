using System.Globalization;
using System.Text.Json;
using Zelar.Api.Common;
using Zelar.Api.Modules.Records;

namespace Zelar.Api.Modules.Assistant.Tools;

/// <summary>Os parâmetros das ferramentas: o esquema de cada um e a leitura do que o modelo mandou.</summary>
public static class ToolInput
{
    private const int MaxDays = 31;

    public static readonly JsonElement Date = Schema(new { type = "string", description = "Data AAAA-MM-DD." });

    /// <summary>Os tipos de registro pelo nome que a API usa.</summary>
    public static readonly Dictionary<string, RecordType> RecordTypes = Enum.GetValues<RecordType>()
        .ToDictionary(type => JsonNamingPolicy.CamelCase.ConvertName(type.ToString()));

    public static readonly JsonElement FreeText = Schema(new { type = "string" });

    public static JsonElement Schema(object schema) => JsonSerializer.SerializeToElement(schema);

    /// <summary>Os nomes de um enum, como a API os usa.</summary>
    /// <param name="optional">Aceita "", o "não informado".</param>
    public static Dictionary<string, object> OneOf<T>(bool optional = false)
        where T : struct, Enum
    {
        var names = Enum.GetNames<T>().Select(JsonNamingPolicy.CamelCase.ConvertName);
        return new() { ["type"] = "string", ["enum"] = (optional ? names.Prepend("") : names).ToArray() };
    }

    public static JsonElement Described(string description) => Schema(new { type = "string", description });

    public static string Text(this ToolCall call, string name) =>
        call.Input.TryGetValue(name, out var value) && value.ValueKind == JsonValueKind.String
            ? value.GetString()!
            : throw RecordRules.Invalid();

    public static string[] Texts(this ToolCall call, string name) =>
        call.Input.TryGetValue(name, out var value) && value.ValueKind == JsonValueKind.Array
        && value.EnumerateArray().All(item => item.ValueKind == JsonValueKind.String)
            ? [.. value.EnumerateArray().Select(item => item.GetString()!)]
            : throw RecordRules.Invalid();

    public static Guid Id(this ToolCall call, string name) =>
        Guid.TryParse(call.Text(name), out var id) ? id : throw RecordRules.Invalid();

    public static bool Flag(this ToolCall call, string name) =>
        call.Input.TryGetValue(name, out var value) && value.ValueKind is JsonValueKind.True or JsonValueKind.False
            ? value.GetBoolean()
            : throw RecordRules.Invalid();

    /// <returns>Nulo se vazio, que é o "não informado".</returns>
    public static string? Optional(this ToolCall call, string name) =>
        call.Text(name).Trim() is { Length: > 0 } text ? text : null;

    /// <summary>"AAAA-MM-DD HH:mm" no relógio do paciente; nulo se vazio.</summary>
    public static DateTimeOffset? Moment(this ToolCall call, string name, string timeZone)
    {
        if (call.Optional(name) is not { } text)
        {
            return null;
        }

        return DateTime.TryParseExact(
            text, "yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out var local)
            && RecordRules.IsSupported(local.Year)
                ? PatientTime.ToInstant(DateOnly.FromDateTime(local), TimeOnly.FromDateTime(local), timeZone)
                : throw RecordRules.Invalid("Use a hora como AAAA-MM-DD HH:mm.");
    }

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
