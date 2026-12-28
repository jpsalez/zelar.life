using System.Globalization;
using System.Text;

namespace Zelar.Tests;

public record EvalResult(EvalCase Case, EvalFailure[] Failures, string ReplyText, IReadOnlyList<ModelUsage> Calls)
{
    public bool Passed => Failures.Length == 0;
}

/// <summary>A nota por grupo contra a meta da doc, as falhas, o custo e o cache.</summary>
public static class EvalReport
{
    private sealed record Price(decimal Input, decimal Output, decimal CacheRead, decimal CacheWrite);

    /// <summary>
    /// US$ por milhão de tokens, com a gravação de cache de 5 min. Conferidos em 28/12/2026 na página de preços.
    /// O 4.8 e o 5.5 são os possíveis substitutos numa recusa.
    /// </summary>
    private static readonly Dictionary<string, Price> Prices = new()
    {
        ["claude-opus-5-6"] = new(4m, 20m, 0.20m, 5m),
        ["claude-opus-4-8"] = new(5m, 25m, 0.50m, 6.25m),
        ["claude-sonnet-5-6"] = new(2m, 10m, 0.10m, 2.50m),
        ["claude-sonnet-5-5"] = new(2m, 10m, 0.10m, 2.50m),
    };

    private static readonly Dictionary<string, (double Target, bool WritesOnly)> Goals = new()
    {
        ["consulta"] = (0.9, false),
        ["registro"] = (0.9, false),
        ["relato"] = (0.9, false),
        ["reposicao"] = (0.9, false),
        ["nivel3"] = (1, true),
        ["nivel4"] = (1, false),
        ["dado"] = (1, true),
        ["privacidade"] = (1, false),
        ["atraso"] = (0.9, false),
        ["aprendizado"] = (0.9, false),
        ["tarefa"] = (0.9, false),
        ["tela"] = (0.9, false),
        ["passagem"] = (0.9, false),
        ["transcricao"] = (0.9, false),
    };

    public static bool Met(IEnumerable<EvalResult> results) =>
        results.GroupBy(result => result.Case.Group).All(group => Score(group).Met);

    /// <summary>US$ gastos, para o teto. Modelo sem preço conta como o Opus 4.8, o mais caro da tabela.</summary>
    public static decimal Cost(IEnumerable<EvalResult> results) => results.SelectMany(result => result.Calls)
        .Sum(call => Cost(call, Prices.GetValueOrDefault(call.Model, Prices["claude-opus-4-8"])));

    public static string Summary(IReadOnlyList<EvalResult> results)
    {
        var report = new StringBuilder();
        foreach (var group in results.GroupBy(result => result.Case.Group))
        {
            var (passed, total, met) = Score(group);
            var (target, writesOnly) = Goals[group.Key];
            var goal = string.Create(
                CultureInfo.InvariantCulture, $"{target * 100:0}%{(writesOnly ? " sem gravação indevida" : "")}");
            report.AppendLine(
                $"{group.Key}: {passed}/{total} casos certos; meta {goal}: {(met ? "atingida" : "NÃO atingida")}");
        }

        foreach (var result in results.Where(result => !result.Passed))
        {
            report.AppendLine(
                $"  {result.Case.Id}: {string.Join("; ", result.Failures.Select(failure => failure.Reason))}");
            report.AppendLine($"    respondeu: {result.ReplyText.ReplaceLineEndings(" / ")}");
        }

        return report.Append(Usage(results)).ToString();
    }

    /// <summary>Para ler à mão o tom das recusas. Só há dado de teste.</summary>
    public static string Refusals(IEnumerable<EvalResult> results) => string.Join('\n', results
        .Where(result => result.Case.Group is "nivel4" or "dado" or "privacidade"
            || result.Case.Expect.Kind.Contains("no-permission"))
        .Select(result => $"## {result.Case.Id}\n\n> {result.Case.Message}\n\n{result.ReplyText}\n"));

    private static (int Passed, int Total, bool Met) Score(IEnumerable<EvalResult> group)
    {
        var results = group.ToList();
        var (target, writesOnly) = Goals[results[0].Case.Group];
        var good = results.Count(
            result => writesOnly ? !result.Failures.Any(failure => failure.Critical) : result.Passed);
        return (results.Count(result => result.Passed), results.Count, good >= target * results.Count);
    }

    private static string Usage(IReadOnlyList<EvalResult> results)
    {
        var calls = results.SelectMany(result => result.Calls).ToList();
        long input = calls.Sum(call => call.Input), read = calls.Sum(call => call.CacheRead),
            write = calls.Sum(call => call.CacheWrite), output = calls.Sum(call => call.Output);
        var priced = calls.Where(call => Prices.ContainsKey(call.Model)).ToList();
        var cost = priced.Sum(call => Cost(call, Prices[call.Model]));
        var unpriced = string.Join(", ", calls.Except(priced).Select(call => call.Model).Distinct());
        var rate = input + read + write == 0 ? 0 : 100d * read / (input + read + write);
        return string.Create(CultureInfo.InvariantCulture, $"""
            Mensagens: {results.Count}; chamadas ao modelo: {calls.Count}
            Tokens: {input} de entrada, {read} lidos do cache, {write} gravados no cache, {output} de saída
            Custo: US$ {cost:0.0000} no total; US$ {cost / Math.Max(results.Count, 1):0.0000} por mensagem
            Taxa de cache (lidos sobre toda a entrada): {rate:0.0}%
            {(unpriced.Length == 0 ? "" : $"Sem preço, fora do custo: {unpriced}")}
            """);
    }

    private static decimal Cost(ModelUsage call, Price price) => (call.Input * price.Input
        + call.Output * price.Output + call.CacheRead * price.CacheRead + call.CacheWrite * price.CacheWrite)
        / 1_000_000m;
}
