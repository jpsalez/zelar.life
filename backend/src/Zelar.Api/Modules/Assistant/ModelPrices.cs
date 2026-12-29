namespace Zelar.Api.Modules.Assistant;

/// <summary>
/// US$ por milhão de tokens, com a gravação de cache de 5 min. Conferidos em 28/12/2026 na página de preços. O 4.8 e
/// o Sonnet 5.5 são os possíveis substitutos numa recusa.
/// </summary>
public static class ModelPrices
{
    private sealed record Price(decimal Input, decimal Output, decimal CacheRead, decimal CacheWrite);

    private static readonly Price MostExpensive = new(5m, 25m, 0.50m, 6.25m);

    private static readonly Dictionary<string, Price> Prices = new()
    {
        ["claude-opus-5-6"] = new(4m, 20m, 0.20m, 5m),
        ["claude-opus-4-8"] = MostExpensive,
        ["claude-sonnet-5-6"] = new(2m, 10m, 0.10m, 2.50m),
        ["claude-sonnet-5-5"] = new(2m, 10m, 0.10m, 2.50m),
        // Até 100 mil tokens de entrada; o resumo da passagem fica muito abaixo disso.
        ["claude-haiku-5-5"] = new(0.10m, 0.50m, 0.01m, 0.125m),
    };

    public static bool Knows(string model) => Prices.ContainsKey(model);

    /// <summary>US$ de uma chamada. Modelo sem preço conta como o mais caro da tabela.</summary>
    public static decimal Cost(string model, long input, long output, long cacheRead, long cacheWrite)
    {
        var price = Prices.GetValueOrDefault(model, MostExpensive);
        return (input * price.Input + output * price.Output + cacheRead * price.CacheRead
            + cacheWrite * price.CacheWrite) / 1_000_000m;
    }
}
