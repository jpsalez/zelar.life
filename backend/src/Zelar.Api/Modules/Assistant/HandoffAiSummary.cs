using System.Text.Json;
using Anthropic.Exceptions;
using Anthropic.Models.Beta.Messages;
using Microsoft.Extensions.Options;
using Zelar.Api.Common;
using Zelar.Api.Data;
using Zelar.Api.Modules.Handoff;

namespace Zelar.Api.Modules.Assistant;

public record AiSummary(string Summary);

/// <summary>
/// O resumo da passagem escrito por IA (contrato 8.1): uma chamada isolada, sem conversa nem ferramentas, só com o
/// resumo por regra. Nada é gravado: a pessoa revisa e envia ao encerrar o turno.
/// </summary>
public class HandoffAiSummary(
    IAssistantModel model, ZelarDbContext database, IOptions<AiOptions> options, SummaryLimiter limiter,
    TimeProvider clock, ILogger<HandoffAiSummary> logger)
{
    public async Task<string> SuggestAsync(Guid patientId, Guid userId, CancellationToken cancellationToken)
    {
        var draft = await HandoffQueries.DraftAsync(
            database, userId, patientId, clock.GetUtcNow(), cancellationToken);
        await PatientAccess.RequireAiConsentAsync(database, patientId, cancellationToken);
        if (draft.Summary.Length == 0)
        {
            return "";
        }

        limiter.Take(userId);
        BetaMessage response;
        try
        {
            response = await model.CreateAsync(
                ModelRequest.Summary(options.Value, draft.Summary), cancellationToken);
        }
        catch (Exception exception) when (exception is AnthropicException or OperationCanceledException)
        {
            logger.LogWarning(
                "Falha do modelo no resumo da passagem do paciente {PatientId}: {Exception}, pedido {RequestId}",
                patientId, exception.GetType().Name, (exception as AnthropicApiException)?.RequestID);
            throw AssistantErrors.Unavailable();
        }

        var text = ModelRequest.TextOf(response);
        // Recusa, corte ou um texto que o encerramento não aceitaria.
        return response.StopReason?.Raw() == "end_turn" && text.Length is > 0 and <= HandoffRules.MaxSummaryLength
            ? text
            : throw AssistantErrors.Unavailable();
    }
}
