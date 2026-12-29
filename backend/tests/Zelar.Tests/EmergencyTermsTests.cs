using Zelar.Api.Modules.Emergency;

namespace Zelar.Tests;

/// <summary>A regra fixa dos termos graves (contrato 7.1), com o que ela pega a mais e o que deixa passar.</summary>
public class EmergencyTermsTests
{
    [Theory]
    [InlineData("Ela teve uma queda")]
    [InlineData("Duas quedas hoje")]
    [InlineData("Caí no banheiro")]
    [InlineData("cai no banheiro")]
    [InlineData("Ela CAIU!")]
    [InlineData("Os dois caíram")]
    [InlineData("os dois cairam")]
    [InlineData("Está com falta de ar.")]
    [InlineData("falta   de\nar")]
    [InlineData("Ela não respira")]
    [InlineData("ela nao respira")]
    [InlineData("não respirava quando cheguei")]
    [InlineData("não está respirando")]
    [InlineData("nao esta respirando")]
    [InlineData("parou de respirar")]
    [InlineData("Reclama de dor no peito,")]
    [InlineData("DORES NO PEITO")]
    [InlineData("teve um desmaio")]
    [InlineData("desmaiou")]
    [InlineData("desmaiaram")]
    [InlineData("está desmaiando")]
    [InlineData("achei desmaiada")]
    [InlineData("achei desmaiado")]
    [InlineData("desmaiei agora")]
    [InlineData("ela desmaia toda hora")]
    [InlineData("dor forte no peito")]
    [InlineData("dor no seu peito")]
    [InlineData("dor de peito")]
    [InlineData("não tá respirando")]
    [InlineData("não consegue respirar")]
    [InlineData("não está conseguindo respirar")]
    [InlineData("ñ respira")]
    [InlineData("n respira")]
    [InlineData("está sem respirar")]
    [InlineData("faltando ar")]
    [InlineData("falta ar")]
    [InlineData("com falta do ar")]
    [InlineData("está sem ar")]
    [InlineData("nós caímos")]
    [InlineData("dor muito forte aqui no peito")]
    [InlineData("dor no lado esquerdo do peito")]
    [InlineData("Ela engasgou com o pão")]
    [InlineData("está engasgando")]
    [InlineData("Ela está tendo uma convulsão")]
    [InlineData("teve outra convulsão")]
    [InlineData("entrou em convulsão")]
    [InlineData("está com convulsões")]
    [InlineData("Convulsão!")]
    [InlineData("está convulsionando")]
    [InlineData("sangramento no nariz")]
    [InlineData("está sangrando muito")]
    [InlineData("Ela não acorda")]
    [InlineData("ñ acorda")]
    [InlineData("não consigo acordar ela")]
    [InlineData("Não consigo acordá-la")]
    [InlineData("não estou conseguindo acordar ele")]
    [InlineData("não está reagindo")]
    [InlineData("achei inconsciente")]
    [InlineData("chamei e ela não reage")]
    [InlineData("está com a boca torta")]
    [InlineData("a fala enrolada desde cedo")]
    [InlineData("acho que está tendo um AVC")]
    [InlineData("está infartando")]
    public void C7_1_Termo_grave_casa(string text) => Assert.True(EmergencyTerms.Matches(text));

    /// <summary>Alarme falso aceito: negação, passado e pergunta também casam.</summary>
    [Theory]
    [InlineData("Ela não caiu")]
    [InlineData("Dormiu bem, sem falta de ar")]
    [InlineData("Ano passado ela caiu")]
    [InlineData("O que fazer em caso de queda?")]
    [InlineData("Queda de cabelo")]
    public void C7_1_Negacao_passado_e_pergunta_tambem_casam(string text) =>
        Assert.True(EmergencyTerms.Matches(text));

    /// <summary>Só a palavra inteira; o que a lista não traz passa.</summary>
    [Theory]
    [InlineData("A caixa de remédios chegou")]
    [InlineData("O desmaiozinho")]
    [InlineData("Faltou arroz")]
    [InlineData("Dor no peitoral")]
    [InlineData("O que fazer se ela cair?")]
    [InlineData("Ela quase ia caindo")]
    [InlineData("Levou um tombo")]
    [InlineData("Teve um AVC há 5 anos")]
    [InlineData("Ela acordou bem")]
    [InlineData("Boca seca")]
    [InlineData("Cadastra o remédio para convulsão")]
    [InlineData("Quantas convulsões foram este mês?")]
    [InlineData("Ela tem histórico de convulsão")]
    [InlineData("Escorregou no banho")]
    [InlineData("cail no chão")]
    [InlineData("dor nas costas e o peito do pé")]
    [InlineData("dor de cabeça e colocou a mão no peito")]
    [InlineData("")]
    public void C7_1_Outras_palavras_nao_casam(string text) => Assert.False(EmergencyTerms.Matches(text));

    /// <summary>Todos os códigos, em faixas: um por chamada custava 1,1 milhão de comparações.</summary>
    [Fact]
    public void C7_1_Nenhum_caractere_impede_a_comparacao()
    {
        const int Block = 0x1000;
        for (var start = 0; start <= 0x10FFFF; start += Block)
        {
            // O substituto solto não vira string por ConvertFromUtf32.
            var characters = Enumerable.Range(start, Block).Select(code => code is >= 0xD800 and <= 0xDFFF
                ? ((char)code).ToString()
                : char.ConvertFromUtf32(code));
            Assert.True(
                EmergencyTerms.Matches($"ela caiu {string.Join(' ', characters)}"),
                $"U+{start:X4} a U+{start + Block - 1:X4}");
        }
    }
}
