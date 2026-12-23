using System.Text.Json;
using System.Text.Json.Serialization;

namespace Zelar.Api.Common;

public static class ApiJson
{
    /// <summary>Enumerações como texto, nos valores dos tipos do front (`every_day`).</summary>
    public static readonly JsonStringEnumConverter Enums =
        new(JsonNamingPolicy.SnakeCaseLower, allowIntegerValues: false);

    /// <summary>O mesmo formato da API, para o que é guardado como JSON.</summary>
    public static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web)
    {
        Converters = { Enums },
        // O jsonb reordena as chaves, e o "kind" das uniões deixa de vir primeiro.
        AllowOutOfOrderMetadataProperties = true,
    };
}

/// <summary>
/// O PostgreSQL não aceita o caractere nulo em texto, e a falha levaria trechos do registro para o log.
/// </summary>
public class NullCharacterRejectingConverter : JsonConverter<string>
{
    public override string Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        var text = reader.GetString()!;
        return text.Contains('\0') ? throw new JsonException("Texto com caractere nulo.") : text;
    }

    public override void Write(Utf8JsonWriter writer, string value, JsonSerializerOptions options) =>
        writer.WriteStringValue(value);

    public override string ReadAsPropertyName(
        ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) =>
        Read(ref reader, typeToConvert, options);

    public override void WriteAsPropertyName(
        Utf8JsonWriter writer, string value, JsonSerializerOptions options) => writer.WritePropertyName(value);
}
