using Zelar.Api.Modules.Assistant.Tools;
using Zelar.Api.Modules.Plan;

namespace Zelar.Tests;

public class DoseMatchTests
{
    [Theory]
    [InlineData("50 mg", 1, true)]
    [InlineData("50MG", 1, true)]
    [InlineData("  50   mg ", 1, true)]
    [InlineData("1 comprimido", 1, true)]
    [InlineData("um comprimido de 50 mg", 1, true)]
    [InlineData("100 mg", 2, true)]
    [InlineData("dois comprimidos", 2, true)]
    [InlineData("meio comprimido", 0.5, true)]
    [InlineData("1/2 comprimido", 0.5, true)]
    [InlineData("0,5 comprimido", 0.5, true)]
    [InlineData("0.5 comprimido", 0.5, true)]
    [InlineData("25 mg", 0.5, true)]
    [InlineData("1,5 comprimidos", 1.5, true)]
    [InlineData("75 mg", 1.5, true)]
    [InlineData("meio comprimido", 1, false)]
    [InlineData("1 1/2 comprimido", 10.5, false)]
    [InlineData("um comprimido e meio", 1, false)]
    [InlineData("100 mg", 1, false)]
    [InlineData("2 comprimidos", 1, false)]
    [InlineData("50 mg", 2, false)]
    [InlineData("1 gota", 1, false)]
    [InlineData("50 g", 1, false)]
    [InlineData("50 mcg", 1, false)]
    [InlineData("50", 1, false)]
    [InlineData("-50 mg", 1, false)]
    [InlineData("a dose de sempre", 1, false)]
    [InlineData("o de 50 mg", 1, false)]
    [InlineData("", 1, false)]
    public void C8_P2_Dose_dita_bate_com_a_quantidade_ou_o_total(string stated, double amount, bool matches) =>
        AssertMatch(matches, stated, "50 mg", MedicationForm.Tablet, amount);

    [Theory]
    [InlineData("7.000 UI", "7.000 UI", true)]
    [InlineData("7000 UI", "7.000 UI", true)]
    [InlineData("7.000 UI", "7000 UI", true)]
    [InlineData("7 UI", "7.000 UI", false)]
    [InlineData("7,000 UI", "7.000 UI", false)]
    [InlineData("7 000 UI", "7.000 UI", false)]
    [InlineData("1 ui", "1.000 UI", false)]
    [InlineData("1000 ui", "1.000 UI", true)]
    [InlineData("2,5 mg", "2.5 mg", true)]
    [InlineData("25 mg", "2,5 mg", false)]
    [InlineData("0,500 mg", "0.5 mg", true)]
    [InlineData("500 mg", "0.500 mg", false)]
    public void C8_P2_Ponto_de_milhar_nao_e_decimal(string stated, string strength, bool matches) =>
        AssertMatch(matches, stated, strength, MedicationForm.Capsule, 1);

    [Theory]
    [InlineData(MedicationForm.Ml, "5 ml", true)]
    [InlineData(MedicationForm.Ml, "5ml", true)]
    [InlineData(MedicationForm.Ml, "5 ml de 250 mg", true)]
    [InlineData(MedicationForm.Ml, "1250 mg", false)]
    [InlineData(MedicationForm.Ml, "250 mg", false)]
    [InlineData(MedicationForm.Ml, "5 gotas", false)]
    [InlineData(MedicationForm.Drops, "5 gotas", true)]
    [InlineData(MedicationForm.Drops, "1250 mg", false)]
    [InlineData(MedicationForm.Drops, "5 ml", false)]
    [InlineData(MedicationForm.Ointment, "1250 mg", false)]
    [InlineData(MedicationForm.Sachet, "1.250 mg", true)]
    public void C8_P2_Total_so_no_que_se_conta(MedicationForm form, string stated, bool matches) =>
        AssertMatch(matches, stated, "250 mg", form, 5);

    [Theory]
    [InlineData(MedicationForm.Drops, "500 mg")]
    [InlineData(MedicationForm.Ml, "250 mg")]
    [InlineData(MedicationForm.Ointment, "100 UI")]
    public void C8_P2_Forca_sozinha_nao_e_dose_no_que_nao_se_conta(MedicationForm form, string strength) =>
        AssertMatch(false, strength, strength, form, 1);

    private static void AssertMatch(
        bool expected, string stated, string strength, MedicationForm form, double amount)
    {
        var plan = new MedicationData(
            "Remédio", strength, form, amount, MedicationRoute.Oral, new FixedTimes(["20:00"]), new EveryDay(),
            Condition.None, new Continuous());

        Assert.Equal(expected, DoseMatch.Matches(stated, plan));
    }
}
