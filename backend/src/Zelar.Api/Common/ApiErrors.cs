using System.Text.Json;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.EntityFrameworkCore;

namespace Zelar.Api.Common;

/// <summary>Erro de regra de negócio; a mensagem é mostrada ao usuário.</summary>
public class ApiError(int status, string code, string message, object? current = null) : Exception(message)
{
    public int Status { get; } = status;
    public string Code { get; } = code;

    /// <summary>Estado atual, devolvido a quem editou uma versão antiga.</summary>
    public object? Current { get; } = current;

    /// <summary>Campos a mais na resposta, que o front usa para decidir o que perguntar.</summary>
    public Dictionary<string, object?> Extensions { get; } = [];

    public static ApiError NotFound() => new(404, "not_found", "Não encontrado.");
}

public static class ApiErrors
{
    public static void AddApiErrors(this IServiceCollection services) =>
        services.AddProblemDetails(options => options.CustomizeProblemDetails = context =>
        {
            var problem = context.ProblemDetails;
            var error = context.Exception as ApiError;
            var (code, message) = error is null
                ? Describe(context.HttpContext.Response.StatusCode, context.HttpContext.Request.Path)
                : (error.Code, error.Message);

            problem.Extensions["code"] = code;
            problem.Detail = message;
            if (error?.Current is { } current)
            {
                problem.Extensions["current"] = current;
            }

            foreach (var (name, value) in error?.Extensions ?? [])
            {
                problem.Extensions[name] = value;
            }

            // A validação nomeia o campo como no C#; a API fala camelCase.
            if (problem is HttpValidationProblemDetails validation)
            {
                validation.Errors = validation.Errors.ToDictionary(
                    field => string.Join('.', field.Key.Split('.').Select(JsonNamingPolicy.CamelCase.ConvertName)),
                    field => field.Value);
            }
        });

    public static void UseApiErrors(this WebApplication app)
    {
        app.UseExceptionHandler(new ExceptionHandlerOptions
        {
            StatusCodeSelector = exception => exception switch
            {
                ApiError error => error.Status,
                DbUpdateConcurrencyException => StatusCodes.Status409Conflict,
                BadHttpRequestException badRequest => badRequest.StatusCode,
                _ => StatusCodes.Status500InternalServerError,
            },
            // Erros esperados não são falha do servidor e não vão para o log.
            SuppressDiagnosticsCallback = context =>
                context.Exception is ApiError or DbUpdateConcurrencyException or BadHttpRequestException,
        });
        app.UseStatusCodePages();
    }

    private static (string Code, string Message) Describe(int status, PathString path) => status switch
    {
        StatusCodes.Status401Unauthorized => ("unauthenticated", "Entre novamente para continuar."),
        StatusCodes.Status403Forbidden => ("forbidden", "Você não tem permissão para isso."),
        StatusCodes.Status404NotFound => ("not_found", "Não encontrado."),
        StatusCodes.Status409Conflict => ("conflict", "Alguém alterou isto antes de você. Atualize e tente de novo."),
        StatusCodes.Status413PayloadTooLarge when path.Value!.Contains("/photos/") =>
            ("photo_too_large", "A foto passa de 10 MB."),
        StatusCodes.Status413PayloadTooLarge when path.Value!.EndsWith("/prescription-readings") =>
            ("photo_too_large", "A foto passa de 5 MB."),
        StatusCodes.Status413PayloadTooLarge => ("payload_too_large", "O envio é grande demais."),
        StatusCodes.Status429TooManyRequests => ("rate_limited", "Muitas tentativas. Aguarde um pouco."),
        >= StatusCodes.Status500InternalServerError => ("internal_error", "Algo deu errado. Tente de novo."),
        _ => ("validation", "Confira os dados enviados."),
    };
}
