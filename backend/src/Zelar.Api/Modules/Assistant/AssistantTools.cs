using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Anthropic.Models.Beta.Messages;
using Zelar.Api.Common;
using Zelar.Api.Data;

namespace Zelar.Api.Modules.Assistant;

/// <summary>
/// Uma ferramenta do assistente: para criar outra, implemente e registre no contêiner. A permissão é conferida por
/// ela, em <see cref="ExecuteAsync"/>, e um <see cref="ApiError"/> volta ao modelo como erro.
/// </summary>
public interface IAssistantTool
{
    string Name { get; }
    string Description { get; }

    /// <summary>As propriedades do esquema; todas são obrigatórias.</summary>
    IReadOnlyDictionary<string, JsonElement> Parameters { get; }

    Task<ToolOutcome> ExecuteAsync(ToolCall call, CancellationToken cancellationToken);
}

/// <param name="Position">A ordem da chamada no turno, para derivar ids que não se repetem num reenvio.</param>
/// <param name="PersonText">O que a pessoa escreveu neste turno.</param>
public record ToolCall(
    Guid PatientId, Guid UserId, Guid MessageId, int Position, IReadOnlyDictionary<string, JsonElement> Input,
    string PersonText);

public record ToolOutcome(string Result)
{
    public bool IsError { get; init; }
    public Saved? Saved { get; init; }
    public Source? Source { get; init; }

    /// <summary>Encerra o turno: é a resposta do app, sem voltar ao modelo.</summary>
    public ReplyBody? Closing { get; init; }

    /// <summary>Gravada junto com a resposta que a mostra.</summary>
    public PendingAction? Proposal { get; init; }
}

/// <summary>A lista fixa, igual para todos e sempre na mesma ordem, o que mantém o cache.</summary>
public class AssistantTools(
    IEnumerable<IAssistantTool> tools, ZelarDbContext database, ILogger<AssistantTools> logger)
{
    private readonly IAssistantTool[] _tools = [.. tools.OrderBy(tool => tool.Name, StringComparer.Ordinal)];

    public BetaToolUnion[] Definitions() => [.. _tools.Select(tool => new BetaTool
    {
        Name = tool.Name,
        Description = tool.Description,
        Strict = true,
        InputSchema = InputSchema.FromRawUnchecked(new Dictionary<string, JsonElement>
        {
            ["type"] = JsonSerializer.SerializeToElement("object"),
            ["properties"] = JsonSerializer.SerializeToElement(tool.Parameters),
            ["required"] = JsonSerializer.SerializeToElement(tool.Parameters.Keys),
            ["additionalProperties"] = JsonSerializer.SerializeToElement(false),
        }),
    })];

    /// <summary>Muda quando o nome, a descrição ou o esquema de alguma ferramenta muda.</summary>
    public string Fingerprint(string instructions)
    {
        var definitions = _tools.Select(tool => new { tool.Name, tool.Description, tool.Parameters });
        var bytes = Encoding.UTF8.GetBytes(instructions + JsonSerializer.Serialize(definitions));
        return Convert.ToHexString(SHA256.HashData(bytes))[..16];
    }

    public async Task<ToolOutcome> ExecuteAsync(
        string name, ToolCall call, CancellationToken cancellationToken)
    {
        var tool = _tools.SingleOrDefault(tool => tool.Name == name);
        if (tool is null)
        {
            return Error("Ferramenta desconhecida.");
        }

        try
        {
            return await tool.ExecuteAsync(call, cancellationToken);
        }
        // Inclusive o cancelamento: aqui ele é o prazo do turno, e o que já foi gravado precisa ser mostrado.
        catch (Exception exception)
        {
            database.ChangeTracker.Clear();
            if (exception is ApiError error)
            {
                return Error(error.Message);
            }

            // A mensagem da exceção pode trazer dado de saúde.
            logger.LogError(
                "Falha na ferramenta {Tool} da mensagem {MessageId}: {Exception}",
                name, call.MessageId, exception.GetType().Name);
            return Error("Não foi possível executar.");
        }
    }

    public static ToolOutcome Error(string message) => new(message) { IsError = true };
}
