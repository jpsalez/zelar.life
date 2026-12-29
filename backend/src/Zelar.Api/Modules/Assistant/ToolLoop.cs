using System.Text.Json;
using Anthropic.Exceptions;
using Anthropic.Models.Beta.Messages;
using Microsoft.Extensions.Options;
using Zelar.Api.Common;
using Zelar.Api.Data;

namespace Zelar.Api.Modules.Assistant;

public enum TurnEnd
{
    Answered,
    Failed,
    ContextFull,
}

/// <summary>Chama o modelo e executa o que ele pedir até haver resposta. Nada roda dentro de transação.</summary>
public class ToolLoop(
    IAssistantModel model, AssistantTools tools, ZelarDbContext database, IOptions<AiOptions> options,
    ILogger<ToolLoop> logger)
{
    private const int MaxCalls = 8;
    private const string Refusal =
        "Não posso ajudar com isso. Fale com quem organiza o cuidado ou o médico. Em caso grave, ligue 192.";

    public async Task<TurnEnd> RunAsync(Turn turn, CancellationToken cancellationToken)
    {
        var definitions = tools.Definitions();
        var retried = false;
        for (var call = 1; call <= MaxCalls; call++)
        {
            var response = await CallAsync(turn, definitions, cancellationToken);
            switch (response?.StopReason?.Raw())
            {
                case "end_turn" when ModelRequest.TextOf(response) is { Length: > 0 } text:
                    turn.Answer(new() { Text = text }, Keep(turn, response));
                    return TurnEnd.Answered;
                case "tool_use" when call < MaxCalls:
                    Keep(turn, response);
                    if (await RunToolsAsync(turn, response, cancellationToken) is { } closing)
                    {
                        turn.Answer(closing);
                        return TurnEnd.Answered;
                    }

                    retried = false;
                    break;
                // Depois de gravar, a recusa vale como falha: fora do histórico, a gravação seria refeita.
                case "refusal" when turn.Saved.Count == 0:
                    turn.Refuse(Refusal);
                    return TurnEnd.Answered;
                // A resposta é descartada inteira; repetir costuma dar certo.
                case "schema_enforcement_failed" when !retried:
                    retried = true;
                    break;
                case "model_context_window_exceeded":
                    return TurnEnd.ContextFull;
                default:
                    return TurnEnd.Failed;
            }
        }

        return TurnEnd.Failed;
    }

    /// <returns>Nulo se o serviço falhou, depois das repetições do SDK, ou se o prazo venceu.</returns>
    private async Task<BetaMessage?> CallAsync(
        Turn turn, BetaToolUnion[] definitions, CancellationToken cancellationToken)
    {
        try
        {
            // Retirado o acesso ou o consentimento no meio do turno, nada mais vai ao provedor.
            await PatientAccess.RequireAsync(
                database, turn.UserId, turn.PatientId, Permission.UseAssistant, cancellationToken);
            await PatientAccess.RequireAiConsentAsync(database, turn.PatientId, cancellationToken);
            var response = await model.CreateAsync(
                ModelRequest.Build(options.Value, definitions, turn.Messages), cancellationToken);
            logger.LogInformation(
                "Mensagem {MessageId}: resposta {ResponseId}, {StopReason}, {Input} tokens de entrada, "
                + "{CacheRead} do cache, {Output} de saída",
                turn.MessageId, response.ID, response.StopReason?.Raw(), response.Usage.InputTokens,
                response.Usage.CacheReadInputTokens, response.Usage.OutputTokens);
            return response;
        }
        catch (Exception exception) when (exception is AnthropicException or OperationCanceledException)
        {
            logger.LogWarning(
                "Falha do modelo na mensagem {MessageId}: {Exception}, pedido {RequestId}",
                turn.MessageId, exception.GetType().Name, (exception as AnthropicApiException)?.RequestID);
            return null;
        }
        // No teto de gasto, o que o turno já gravou ainda precisa ser contado.
        catch (ApiError error) when (error.Code == "ai_unavailable" && turn.Saved.Count > 0)
        {
            return null;
        }
    }

    /// <summary>Guarda os blocos como vieram, inclusive os de raciocínio.</summary>
    private static AssistantMessage Keep(Turn turn, BetaMessage response)
    {
        var message = new AssistantMessage
        {
            ConversationId = turn.ConversationId,
            Segment = turn.Segment,
            From = MessageFrom.Assistant,
            Content = $"[{string.Join(',', response.Content.Select(block => block.Json.GetRawText()))}]",
            Model = response.Model.Raw(),
            InputTokens = response.Usage.InputTokens,
            OutputTokens = response.Usage.OutputTokens,
            CacheReadTokens = response.Usage.CacheReadInputTokens ?? 0,
            CacheWriteTokens = response.Usage.CacheCreationInputTokens ?? 0,
        };
        turn.Added.Add(message);
        return message;
    }

    /// <summary>Todos os resultados voltam numa só mensagem.</summary>
    /// <returns>A resposta do app, se uma ferramenta encerrou o turno.</returns>
    private async Task<ReplyBody?> RunToolsAsync(
        Turn turn, BetaMessage response, CancellationToken cancellationToken)
    {
        var results = new List<object>();
        ReplyBody? closing = null;
        foreach (var block in response.Content)
        {
            if (!block.TryPickToolUse(out var use))
            {
                continue;
            }

            var outcome = closing is null
                ? await ExecuteAsync(turn, use, cancellationToken)
                : AssistantTools.Error("Uma pergunta ou proposta por vez.");
            closing ??= outcome.Closing;
            turn.Proposal ??= outcome.Proposal;
            if (outcome.Saved is { } saved)
            {
                turn.Saved.Add(saved);
            }

            if (outcome.Source is { } source)
            {
                turn.Sources.Add(source);
            }

            results.Add(new
            {
                type = "tool_result",
                tool_use_id = use.ID,
                content = outcome.Result,
                is_error = outcome.IsError,
            });
        }

        turn.Add(MessageFrom.Tool, JsonSerializer.Serialize(results));
        return closing;
    }

    private async Task<ToolOutcome> ExecuteAsync(
        Turn turn, BetaToolUseBlock use, CancellationToken cancellationToken)
    {
        var outcome = await tools.ExecuteAsync(
            use.Name,
            new(turn.PatientId, turn.UserId, turn.MessageId, turn.ToolCalls++, use.Input, turn.PersonText),
            cancellationToken);
        // Um cartão por resposta: o do que foi gravado já tem o "Desfazer".
        var card = outcome.Proposal is not null || outcome.Closing?.Kind == ReplyKind.NoPermission;
        return card && turn.Saved.Count > 0
            ? AssistantTools.Error("Já há um cartão nesta resposta. Peça para propor na próxima mensagem.")
            : outcome;
    }
}
