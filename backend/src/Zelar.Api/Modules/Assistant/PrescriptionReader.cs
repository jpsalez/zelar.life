using Anthropic.Models.Beta.Messages;
using Microsoft.Extensions.Options;
using Zelar.Api.Common;
using Zelar.Api.Modules.Records;

namespace Zelar.Api.Modules.Assistant;

/// <summary>
/// A foto da receita (contrato 2.11): uma chamada isolada, sem conversa nem ferramentas. A foto não é guardada e
/// nada vai para o plano: os itens só preenchem o formulário, que o responsável revisa e salva.
/// </summary>
public class PrescriptionReader(
    IAssistantModel model, TurnStore turns, IOptions<AiOptions> options, TimeProvider clock,
    ILogger<PrescriptionReader> logger)
{
    private const int MaxSizeMegabytes = 5;
    // O corpo leva também os cabeçalhos do multipart.
    public const int MaxBodyBytes = MaxSizeMegabytes * 1024 * 1024 + 64 * 1024;
    // O maior lado que a API aceita; abaixo disso ela mesma reduz a imagem.
    private const int MaxSidePixels = 8000;

    public async Task<PrescriptionMedication[]> ReadAsync(
        Guid patientId, Guid userId, IFormFile photo, CancellationToken cancellationToken)
    {
        var (contentType, content) = await ReadImageAsync(photo, cancellationToken);
        var patient = await turns.CountPaidCallAsync(
            patientId, userId, Permission.Edit, cancellationToken);
        var request = PrescriptionRequest.Build(options.Value, contentType, content);
        var response = await AskAsync(patientId, request, cancellationToken);
        // Uma resposta fora do formato pode vir certa na segunda vez.
        if (response.StopReason?.Raw() == "schema_enforcement_failed")
        {
            response = await AskAsync(patientId, request, cancellationToken);
        }

        var today = PatientTime.ToDate(clock.GetUtcNow(), patient.TimeZone);
        return response.StopReason?.Raw() switch
        {
            "end_turn" => PrescriptionMedication.Read(ModelRequest.TextOf(response), today)
                ?? throw AssistantErrors.Unavailable(),
            // Recusar a imagem é, para quem enviou, o mesmo que não conseguir ler.
            "refusal" => [],
            _ => throw AssistantErrors.Unavailable(),
        };
    }

    private static async Task<(string ContentType, byte[] Content)> ReadImageAsync(
        IFormFile photo, CancellationToken cancellationToken)
    {
        var image = await PhotoRules.ReadImageAsync(photo, MaxSizeMegabytes, cancellationToken);
        var (width, height) = ImageSize.Of(image.ContentType, image.Content) ?? throw PhotoRules.InvalidType();
        if (width <= 0 || height <= 0)
        {
            throw PhotoRules.InvalidType();
        }

        return Math.Max(width, height) <= MaxSidePixels
            ? image
            : throw new ApiError(
                409, "photo_too_large", $"A foto passa de {MaxSidePixels} pixels de lado. Envie uma menor.");
    }

    private Task<BetaMessage> AskAsync(
        Guid patientId, MessageCreateParams request, CancellationToken cancellationToken) =>
        model.AskAsync(request, logger, "receita", patientId, cancellationToken);
}
