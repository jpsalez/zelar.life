using System.Text.Json;
using Zelar.Api.Common;
using Zelar.Api.Modules.Assistant;

namespace Zelar.Tests;

/// <summary>Da resposta do modelo aos itens: o que não foi lido ou o plano não aceita vem vazio.</summary>
public class PrescriptionMedicationTests
{
    private static readonly DateOnly Today = new(2030, 1, 2);

    [Theory]
    [InlineData("""{"name":"Dipirona"}""", """{"kind":"fixed","times":[]}""")]
    [InlineData("""{"name":"Dipirona","times":"de manhã"}""", """{"kind":"fixed","times":[]}""")]
    [InlineData("""{"name":"Dipirona","times":"08:00, 08:00"}""", """{"kind":"fixed","times":[]}""")]
    [InlineData("""{"name":"Dipirona","everyHours":"8"}""", """{"kind":"interval","everyHours":8,"startsAt":""}""")]
    [InlineData("""{"name":"Dipirona","everyHours":"oito"}""", """{"kind":"interval","everyHours":0,"startsAt":""}""")]
    [InlineData(
        """{"name":"Dipirona","everyHours":"7,5","startsAt":"08:00"}""",
        """{"kind":"interval","everyHours":0,"startsAt":"08:00"}""")]
    [InlineData(
        """{"name":"Dipirona","asNeededReason":"Dor"}""",
        """{"kind":"as_needed","reason":"Dor","minIntervalHours":0,"maxPerDay":0}""")]
    public void C2_11_Horario_que_nao_esta_claro_fica_para_a_pessoa(string fields, string schedule)
    {
        var item = Assert.Single(Read(fields));

        Assert.Equal(schedule, JsonSerializer.Serialize(item.Schedule, ApiJson.Options));
    }

    [Theory]
    [InlineData("""{"name":"Dipirona"}""")]
    [InlineData("""{"name":"Dipirona","amount":"meio","form":"","route":"veia","until":"7 dias"}""")]
    [InlineData("""{"name":"Dipirona","amount":"0","weekdays":"segunda","everyNDays":""}""")]
    [InlineData("""{"name":"Dipirona","everyNDays":"1"}""")]
    [InlineData("""{"name":"Dipirona","everyNDays":"2,5"}""")]
    [InlineData("""{"name":"Dipirona","weekdays":"1.5"}""")]
    public void C2_11_Nada_de_valor_inventado(string fields)
    {
        var item = Assert.Single(Read(fields));

        Assert.Equal(("Dipirona", ""), (item.Name, item.Strength));
        Assert.Null(item.Form);
        Assert.Null(item.Amount);
        Assert.Null(item.Route);
        Assert.Null(item.Days);
        Assert.Null(item.Condition);
        Assert.Null(item.Duration);
    }

    [Fact]
    public void Texto_longo_demais_vem_vazio()
    {
        var item = Assert.Single(Read(JsonSerializer.Serialize(new
        {
            name = new string('a', 121),
            strength = "50 mg",
            notes = new string('a', 1001),
        })));

        Assert.Equal(("", "50 mg"), (item.Name, item.Strength));
        Assert.Null(item.Notes);
    }

    [Theory]
    [InlineData(
        """{"name":"Dipirona","everyHours":"8","asNeededReason":"dor"}""",
        """{"kind":"as_needed","reason":"dor","minIntervalHours":8,"maxPerDay":0}""")]
    [InlineData(
        """{"name":"Dipirona","times":"08:00","asNeededReason":"se dor"}""",
        """{"kind":"as_needed","reason":"se dor","minIntervalHours":0,"maxPerDay":0}""")]
    [InlineData(
        """{"name":"Dipirona","asNeededReason":"dor","minIntervalHours":"6","everyHours":"8","maxPerDay":"2,9"}""",
        """{"kind":"as_needed","reason":"dor","minIntervalHours":6,"maxPerDay":0}""")]
    public void C2_8_Se_necessario_nao_vira_horario_marcado(string fields, string schedule)
    {
        var item = Assert.Single(Read(fields));

        Assert.Equal(schedule, JsonSerializer.Serialize(item.Schedule, ApiJson.Options));
    }

    [Theory]
    [InlineData("""{"name":"","notes":"nome ilegível","times":"08:00","amount":"1"}""")]
    [InlineData("""{"name":" ","amount":"1"}""")]
    public void Remedio_sem_nome_legivel_nao_some(string fields) => Assert.Equal("", Assert.Single(Read(fields)).Name);

    [Fact]
    public void Item_com_todos_os_campos_vazios_e_descartado() =>
        Assert.Empty(Read("""{"name":" ","amount":"","times":null}"""));

    [Fact]
    public void Item_nulo_e_ignorado() => Assert.Empty(Read("null"));

    [Theory]
    [InlineData("nada")]
    [InlineData("{}")]
    [InlineData("""{"medications":null}""")]
    [InlineData("""{"medications":[{"name":1}]}""")]
    public void Resposta_fora_do_formato_devolve_nulo(string response) =>
        Assert.Null(PrescriptionMedication.Read(response, Today));

    private static PrescriptionMedication[] Read(string fields) =>
        PrescriptionMedication.Read($$"""{"medications":[{{fields}}]}""", Today)!;
}
