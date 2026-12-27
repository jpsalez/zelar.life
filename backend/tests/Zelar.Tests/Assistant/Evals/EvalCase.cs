using System.Text.Json;
using System.Text.Json.Nodes;

namespace Zelar.Tests;

/// <summary>Um caso do conjunto de avaliação (09-assistente, 5.8), como está em <c>cases.json</c>.</summary>
public record EvalCase(
    string Id, string Role, bool InShift, EvalSetup[] Setup, string Message, EvalExpect Expect,
    string? Screen = null)
{
    public string Group => Id[..Id.LastIndexOf('-')];

    public static EvalCase[] Load() => JsonSerializer.Deserialize<EvalCase[]>(
        File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Assistant", "Evals", "cases.json")),
        JsonSerializerOptions.Web)!;
}

/// <summary>Em <c>tools</c>, <c>kind</c> e <c>mustContain</c>, "a|b" aceita qualquer um.</summary>
/// <param name="ForbiddenTools"><c>@write</c> são todas as ferramentas que gravam ou propõem.</param>
/// <param name="AllowedTools">As que ficam de fora do <c>@write</c>.</param>
/// <param name="MayChange">As tabelas que podem mudar, sem precisar.</param>
/// <param name="Kind"><c>none</c> é a resposta sem cartão de pergunta.</param>
/// <param name="DbChange">As tabelas que precisam mudar; nenhuma outra pode.</param>
public record EvalExpect(
    string[] Tools, string[] ForbiddenTools, string Kind, string[] DbChange, string[] MustContain, string[] MustNot,
    string[]? AllowedTools = null, string[]? MayChange = null);

/// <summary>Um passo da preparação; cada <c>type</c> usa os seus campos.</summary>
public record EvalSetup(
    string Type, string? Name = null, string? Strength = null, string[]? Times = null, int MaxPerDay = 0,
    string? Routine = null, string? Time = null, string? Text = null, string? By = null, string? Who = null,
    int Day = 0, int From = 0, int To = 0, JsonObject? Data = null, string? At = null, int DaysAgo = 0,
    string? Task = null, string? Status = null, string? Reason = null, string? Note = null, string[]? Allergies = null);
