using Zelar.Api.Modules.Reports;

namespace Zelar.Tests;

public class SentenceRulesTests
{
    [Theory]
    [InlineData("A pressão foi 130/80.", "sistólica 130, diastólica 80", true)]
    [InlineData("A pressão foi 130/80.", "30 mg, 1 de 80", false)]
    [InlineData("A pressão foi 230/90.", "2 doses de 30 mg, 90 ml", false)]
    [InlineData("Caiu no dia 100.", "0 quedas, dia 10/01", false)]
    [InlineData("Foram 104 dez.", "1 queda em 4 dez", false)]
    [InlineData("Tomou 30 mg.", "130 mg", false)]
    [InlineData("Tomou 130 mg.", "30 mg", false)]
    [InlineData("Foram 12.345 passos.", "12.3456", false)]
    [InlineData("A pressão foi 13 por 8.", "Pressão 13 por 8", true)]
    [InlineData("A pressão foi 13 por 8.", "sistólica 13, diastólica 8", true)]
    [InlineData("A pressão foi 13/8.", "sistólica 13, diastólica 8", true)]
    [InlineData("A pressão foi 130x80.", "sistólica 130, diastólica 80", true)]
    [InlineData("A pressão foi 14 por 8.", "sistólica 13, diastólica 8", false)]
    [InlineData("A pressão foi 130x90.", "sistólica 130, diastólica 80", false)]
    [InlineData("Temperatura de 37,5.", "temperatura 37,5", true)]
    [InlineData("Temperatura de 37.5.", "temperatura 37,5", true)]
    [InlineData("Temperatura de 37,50.", "temperatura 37,5", true)]
    [InlineData("Temperatura de 37.", "temperatura 37,5", false)]
    [InlineData("Temperatura de 5.", "temperatura 37,5", false)]
    [InlineData("Bebeu 1.500 ml.", "1500 ml", true)]
    [InlineData("Bebeu 1500 ml.", "1500 ml", true)]
    [InlineData("Bebeu 1,5 ml.", "1500 ml", false)]
    [InlineData("Bebeu 500 ml.", "1.500 ml", false)]
    [InlineData("Bebeu mil e quinhentos ml.", "1500 ml", false)]
    [InlineData("Foram 99999999999999999999999999999999 vezes.", "88888888888888888888888888888888", false)]
    [InlineData("Foram ٣ vezes, às ٩.", "3 vezes às 9", false)]
    [InlineData("De 2 a 3 vezes.", "2 a 3 vezes", true)]
    [InlineData("De 2 a 4 vezes.", "2 a 3 vezes", false)]
    [InlineData("Foi o 2º episódio.", "2 episódios", true)]
    [InlineData("Foi o 3º episódio.", "2 episódios", false)]
    [InlineData("Foram duas vezes.", "2 vezes", true)]
    [InlineData("Dormiu sete horas.", "7 h de sono", true)]
    [InlineData("Foram onze vezes.", "7 h de sono", false)]
    [InlineData("Uma queda, sem números.", "queda", true)]
    [InlineData("Adesão de 50%.", "50% (1 de 2)", true)]
    [InlineData("Adesão de 50 por cento.", "50% (1 de 2)", true)]
    [InlineData("Foi 1 de 2 doses.", "50% (1 de 2)", true)]
    [InlineData("Foram 67 doses.", "67%", false)]
    [InlineData("Adesão de 2%.", "50% (1 de 2)", false)]
    [InlineData("Adesão de 500%.", "1.500%", false)]
    [InlineData("Foi às 8.", "às 08:00", true)]
    [InlineData("Foi às 8 horas.", "às 08:00", true)]
    [InlineData("Foi às 8h30.", "às 08:30", true)]
    [InlineData("Foi 8h30.", "às 08:30", true)]
    [InlineData("Foi às 08:30.", "às 08:30", true)]
    [InlineData("Foi às 8.", "às 09:00", false)]
    [InlineData("Foi às 8h30.", "8 doses de 30 mg", false)]
    [InlineData("Foi às 08:00.", "às 08:30", false)]
    [InlineData("Foi às 100.", "às 10:00", false)]
    [InlineData("Dormiu 7 h 30.", "7 h 30 de sono", true)]
    [InlineData("Dormiu 7h30.", "7 h 30 de sono", false)]
    [InlineData("Foi por volta das 8h30.", "8 doses de 30 mg", false)]
    [InlineData("Foi entre 8h30 e 9h15.", "8 doses, 30 mg, 9 ml, 15 min", false)]
    [InlineData("Foi entre 8h30 e 9h15.", "às 08:30 e às 09:15", true)]
    [InlineData("Foi por volta das 9h.", "9 doses", false)]
    [InlineData("Foi por volta das 9h.", "às 09:00", true)]
    [InlineData("Foi em 4 dez.", "em 04/12", true)]
    [InlineData("Foi em 4 de dezembro.", "em 4 dez", true)]
    [InlineData("Foi em 04/12.", "em 4 de dezembro", true)]
    [InlineData("Foi no dia 4.", "em 4 dez", true)]
    [InlineData("Foi nos dias 4 e 5.", "4 dez e 5 dez", true)]
    [InlineData("Foi em 8 dez.", "4 dez", false)]
    [InlineData("Foi em 4 de janeiro.", "4 dez", false)]
    [InlineData("Foi em 4 de dezembro de 2029.", "4 de dezembro de 2030", false)]
    [InlineData("Foi nos dias 4 e 5.", "4 dez", false)]
    [InlineData("Foi de 4 a 8 de dezembro.", "4 dez", false)]
    [InlineData("Foi em 05/12.", "4 dez", false)]
    [InlineData("No dia 4, 5 doses.", "4 dez e 5 dez", false)]
    public void C9_3_Numero_da_frase_precisa_estar_inteiro_nas_fontes(string sentence, string source, bool passes)
    {
        var numbers = new SentenceNumbers();
        numbers.Add(new([], source));

        Assert.Equal(passes, numbers.Covers(sentence));
    }

    [Theory]
    [InlineData("Foi em 4 de dezembro de 2030, às 9h05.", true)]
    [InlineData("Foi no dia 4, às 9.", true)]
    [InlineData("Foi em 4 de dezembro de 2029.", false)]
    [InlineData("Foi às 09:00.", false)]
    public void C9_3_Data_e_hora_do_registro_valem_como_fonte(string sentence, bool passes)
    {
        var numbers = new SentenceNumbers();
        numbers.Add(new([], "Queda", new DateOnly(2030, 12, 4), new TimeOnly(9, 5)));

        Assert.Equal(passes, numbers.Covers(sentence));
    }

    [Theory]
    [InlineData("No dia 22/12, conversou.", true)]
    [InlineData("No dia 22/11, conversou.", false)]
    [InlineData("No dia 1º/12, conversou.", false)]
    public void C9_3_Dia_seguido_de_barra_e_data_com_mes(string sentence, bool passes)
    {
        var numbers = new SentenceNumbers();
        numbers.Add(new([], "Conversou por 11 min", new DateOnly(2030, 12, 22)));

        Assert.Equal(passes, numbers.Covers(sentence));
    }

    [Theory]
    [InlineData("Há sinais de DEMÊNCIA.")]
    [InlineData("Tem duas infecções.")]
    [InlineData("A queda foi causada pelo tapete.")]
    [InlineData("Caiu por causa do remédio.")]
    [InlineData("Dormiu mal devido ao calor.")]
    [InlineData("Provavelmente está resfriada.")]
    [InlineData("O cuidador foi negligente.")]
    [InlineData("Houve descuido.")]
    [InlineData("Ela deveria beber mais água.")]
    [InlineData("Começou depois de tomar o remédio.")]
    [InlineData("Piorou logo após o banho.")]
    [InlineData("A queda coincide com o remédio.")]
    [InlineData("Ficou assim desde que começou.")]
    [InlineData("Pode estar relacionado ao remédio.")]
    [InlineData("Tontura associada a calor.")]
    [InlineData("A queda está ligada ao tapete.")]
    [InlineData("Isso levou à queda.")]
    [InlineData("O que levou ao desânimo?")]
    [InlineData("A tontura levou a uma queda.")]
    [InlineData("A dor estava ligada ao calor.")]
    [InlineData("A tontura está ligada à pressão.")]
    [InlineData("O número dobrou.")]
    [InlineData("Sentiu tontura depois do remédio.")]
    [InlineData("Logo depois do almoço, caiu.")]
    [InlineData("Caiu após o banho.")]
    [InlineData("O calor explica o sono.")]
    [InlineData("Melhorou graças ao banho.")]
    [InlineData("Dormiu mais em função do calor.")]
    [InlineData("Teve pneumonia.")]
    [InlineData("Teve um AVC.")]
    [InlineData("Sinais de Alzheimer.")]
    [InlineData("Estava desidratada.")]
    [InlineData("Sinais de hipertensão.")]
    [InlineData("Parece estar gripada.")]
    [InlineData("Aparenta cansaço.")]
    [InlineData("Teve um cuidado inadequado.")]
    [InlineData("Demorou demais.")]
    [InlineData("O dia foi excelente.")]
    [InlineData("É preciso beber água.")]
    [InlineData("É importante observar.")]
    [InlineData("Convém observar.")]
    [InlineData("Sugerimos observar.")]
    [InlineData("Vale a pena observar.")]
    [InlineData("Culpou a cuidadora.")]
    [InlineData("Nenhuma queda.")]
    [InlineData("A maioria das doses foi dada.")]
    [InlineData("As quedas dobraram.")]
    [InlineData("Tomou quase todas as doses.")]
    [InlineData("Caiu ontem.")]
    [InlineData("Caiu na semana passada.")]
    [InlineData("Não comeu anteontem.")]
    [InlineData("Está bem hoje.")]
    public void C9_3_Termo_de_diagnostico_causa_ou_juizo(string sentence) =>
        Assert.True(ForbiddenTerms.Appear(sentence));

    [Theory]
    [InlineData("Caiu no quarto e foi ajudada a levantar.")]
    [InlineData("Recusou o almoço porque disse estar sem fome.")]
    [InlineData("Quadra de esportes e indicador de glicemia.")]
    [InlineData("Tomou o remédio de manhã, ao amanhecer.")]
    [InlineData("Comeu metade do almoço na segunda-feira.")]
    [InlineData("Losartana 50 mg após a refeição.")]
    [InlineData("Caminhar depois do almoço.")]
    [InlineData("Tomar depois do café da manhã.")]
    [InlineData("Descansou após as refeições.")]
    [InlineData("Depois do jantar, chá; depois do lanche e depois da ceia, água.")]
    [InlineData("Levou água para o quarto.")]
    [InlineData("Levou a mãe ao médico.")]
    [InlineData("Levou até a cama.")]
    [InlineData("A luz ficou ligada até tarde.")]
    [InlineData("A TV ficou ligada a tarde toda.")]
    [InlineData("Marca na dobra do braço.")]
    public void C9_3_Frase_de_fato_passa(string sentence) => Assert.False(ForbiddenTerms.Appear(sentence));

    [Theory]
    [InlineData("Houve neg\u200Bligência.")]
    [InlineData("Houve neg\u00ADligência.")]
    public void C9_3_Caractere_invisivel_nao_parte_o_termo(string text)
    {
        var prompt = new ReportPrompt(
            null!, ["mood"], new Dictionary<string, SentItem> { ["r1"] = new([Guid.NewGuid()], "Humor") });

        var filtered = SentenceFilter.Apply([new("mood", [new(text, ["r1"])])], prompt);

        Assert.Equal("term", Assert.Single(filtered.Discarded).Reason);
    }
}
