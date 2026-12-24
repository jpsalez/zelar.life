using System.Globalization;
using System.Text.Encodings.Web;
using System.Text.Json;
using Anthropic.Models.Beta.Messages;
using Zelar.Api.Common;
using Zelar.Api.Modules.Team;

namespace Zelar.Api.Modules.Assistant;

/// <summary>O que vai ao modelo. Nada variável vem antes do histórico, para o cache valer.</summary>
public static class ModelRequest
{
    private const int MaxTokens = 16000;
    private static readonly CultureInfo Portuguese = CultureInfo.GetCultureInfo("pt-BR");

    // Acentos como letras: o modelo lê o texto, e o escape só gastaria tokens.
    private static readonly JsonSerializerOptions Readable =
        new(ApiJson.Options) { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    public static readonly string Instructions = ReadInstructions();

    public static MessageCreateParams Build(
        AiOptions options, BetaToolUnion[] tools, IEnumerable<AssistantMessage> messages) => new()
        {
            Model = options.Model,
            MaxTokens = MaxTokens,
            Betas = ["server-side-fallback-2026-07-01"],
            Fallbacks = new Default(),
            OutputConfig = new BetaOutputConfig { Effort = options.Effort },
            CacheControl = new BetaCacheControlEphemeral(),
            System = new List<BetaTextBlockParam>
        {
            new() { Text = Instructions, CacheControl = new BetaCacheControlEphemeral() },
        },
            Tools = tools,
            Messages = [.. messages.Select(ToParam)],
        };

    /// <summary>A fala da pessoa. No começo de um segmento, leva junto as últimas mensagens da tela.</summary>
    public static string PersonContent(string text, IReadOnlyCollection<Message> recent)
    {
        var blocks = new List<object> { TextBlock(text) };
        if (recent.Count > 0)
        {
            var history = recent.Select(message => new { de = message.From, texto = message.Text });
            blocks.Insert(0, TextBlock(
                "Histórico recente da conversa, só como contexto:\n"
                + JsonSerializer.Serialize(history, Readable)));
        }

        return JsonSerializer.Serialize(blocks);
    }

    /// <summary>Apelido e nome são escritos por pessoas, então vão como valores de JSON.</summary>
    public static string Context(
        DateTimeOffset now, string timeZone, string nickname, string userName, Role[] roles, bool onShift)
    {
        var local = TimeZoneInfo.ConvertTime(now, TimeZoneInfo.FindSystemTimeZoneById(timeZone));
        var context = new
        {
            data = local.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            hora = local.ToString("HH:mm", CultureInfo.InvariantCulture),
            diaDaSemana = local.ToString("dddd", Portuguese),
            paciente = nickname,
            quemFala = userName.Split(' ', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault() ?? "",
            papeis = roles,
            emTurno = onShift,
        };
        return JsonSerializer.Serialize($"Contexto do app: {JsonSerializer.Serialize(context, Readable)}");
    }

    public static object TextBlock(string text) => new { type = "text", text };

    /// <summary>O conteúdo guardado volta sem ser reescrito: mudar o histórico é recusado pela API.</summary>
    private static BetaMessageParam ToParam(AssistantMessage message)
    {
        var content = JsonSerializer.Deserialize<JsonElement>(message.Content!);
        return message.From switch
        {
            MessageFrom.Assistant => BetaAssistantMessageParam.FromRawUnchecked(Raw("assistant", content)),
            MessageFrom.System => BetaSystemMessageParam.FromRawUnchecked(Raw("system", content)),
            _ => BetaUserMessageParam.FromRawUnchecked(Raw("user", content)),
        };
    }

    private static Dictionary<string, JsonElement> Raw(string role, JsonElement content) =>
        new() { ["role"] = JsonSerializer.SerializeToElement(role), ["content"] = content };

    private static string ReadInstructions()
    {
        using var stream = typeof(ModelRequest).Assembly.GetManifestResourceStream("Instructions.md")!;
        return new StreamReader(stream).ReadToEnd();
    }
}
