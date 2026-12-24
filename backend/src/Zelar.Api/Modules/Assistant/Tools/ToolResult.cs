using System.Collections.Concurrent;
using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Zelar.Api.Modules.Assistant.Tools;

/// <summary>
/// O resultado como o modelo o lê. Texto livre (motivo, observação, recado) vai sempre como valor de um campo.
/// </summary>
public static class ToolResult
{
    private static readonly ConcurrentDictionary<string, JsonSerializerOptions> ByTimeZone = new();

    public static string Write(object result, string timeZone) =>
        JsonSerializer.Serialize(result, ByTimeZone.GetOrAdd(timeZone, Options));

    public static string LocalTime(DateTimeOffset value, TimeZoneInfo zone) =>
        TimeZoneInfo.ConvertTime(value, zone).ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture);

    private static JsonSerializerOptions Options(string timeZone) => new(ModelRequest.Readable)
    {
        Converters = { new LocalTimeConverter(TimeZoneInfo.FindSystemTimeZoneById(timeZone)) },
    };

    private sealed class LocalTimeConverter(TimeZoneInfo zone) : JsonConverter<DateTimeOffset>
    {
        public override DateTimeOffset Read(
            ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) =>
            throw new NotSupportedException();

        public override void Write(
            Utf8JsonWriter writer, DateTimeOffset value, JsonSerializerOptions options) =>
            writer.WriteStringValue(LocalTime(value, zone));
    }
}
