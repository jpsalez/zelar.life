using Zelar.Api.Common;

namespace Zelar.Api.Modules.Assistant;

public static class AssistantErrors
{
    public static ApiError Unavailable() =>
        new(503, "ai_unavailable", "O assistente está indisponível agora. Tente de novo em instantes.");

    public static ApiError BudgetReached() =>
        new(503, "ai_unavailable", "O assistente chegou ao limite de uso de hoje. Tente de novo mais tarde.");

    public static ApiError TranscriptionFailed() =>
        new(503, "transcription_failed", "Não consegui entender. Tente de novo ou escreva.");

    public static ApiError Busy() =>
        new(409, "assistant_busy", "Aguarde a resposta anterior antes de mandar outra mensagem.");

    public static ApiError DailyLimit() =>
        new(429, "rate_limited", "Você chegou ao limite de mensagens de hoje. Tente de novo amanhã.");
}
