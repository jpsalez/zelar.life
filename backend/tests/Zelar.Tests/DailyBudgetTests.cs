using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Zelar.Api.Common;
using Zelar.Api.Modules.Assistant;

namespace Zelar.Tests;

/// <summary>O teto de gasto com a IA, somado entre todas as pessoas.</summary>
public class DailyBudgetTests
{
    private readonly FakeClock _clock = new(new(2030, 1, 7, 12, 0, 0, TimeSpan.Zero));

    [Fact]
    public void No_teto_a_proxima_chamada_e_recusada_ate_passarem_24_horas()
    {
        var budget = NewBudget(0.004m);
        // US$ 0,001 por resposta no Opus 5.6: 225 tokens de entrada e os 5 de saída do modelo falso.
        for (var call = 0; call < 3; call++)
        {
            budget.Add(FakeAssistantModel.Response("end_turn", inputTokens: 225));
        }

        budget.Require();
        budget.Add(FakeAssistantModel.Response("end_turn", inputTokens: 225));

        Assert.Equal("ai_unavailable", Assert.Throws<ApiError>(budget.Require).Code);
        _clock.Now += TimeSpan.FromDays(1);
        budget.Require();
    }

    [Fact]
    public void Teto_zero_desliga_a_IA() => Assert.Throws<ApiError>(NewBudget(0).Require);

    [Fact]
    public void Modelo_sem_preco_conta_como_o_mais_caro() =>
        Assert.Equal(30m, ModelPrices.Cost("claude-novo", 1_000_000, 1_000_000, 0, 0));

    private DailyBudget NewBudget(decimal limit) => new(
        _clock, Options.Create(new AiOptions { DailyBudgetUsd = limit }), NullLogger<DailyBudget>.Instance);
}
