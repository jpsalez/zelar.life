using Zelar.Api.Modules.Assistant;

namespace Zelar.Tests;

public sealed class HeardMedicationsTests
{
    private static readonly string[] Plan =
        ["Losartana", "Dipirona", "Omeprazol", "Prednisona", "Vitamina D", "Insulina NPH", "AAS", "Aradois", "Clonidina",
            "Lactulose solução", "Sinvastatina"];

    [Theory]
    [InlineData("Deilôs Artana, dado na Maria, às 8", "Dei Losartana, dado na Maria, às 8")]
    [InlineData("Dei-los Artana às 8", "Dei Losartana às 8")]
    [InlineData("dei los artanada caixa nova", "dei Losartana da caixa nova")]
    [InlineData("Dei um comprimido de de pirona.", "Dei um comprimido de Dipirona.")]
    [InlineData("Dei diperona e depirona", "Dei Dipirona e Dipirona")]
    [InlineData("Dei a los artana. Dormiu", "Dei a Losartana. Dormiu")]
    [InlineData("Dei a simvastatina", "Dei a Sinvastatina")]
    [InlineData("Acabou a me prazol, precisa comprar.", "Acabou Omeprazol, precisa comprar.")]
    public void Conserta_o_nome_partido_ou_de_som_parecido(string heard, string expected) =>
        Assert.Equal(expected, HeardMedications.Fix(heard, Plan));

    [Theory]
    [InlineData("Dei a losartana e a dipirona às 8.")]
    [InlineData("Dei prednisolona e metilprednisona")]
    [InlineData("Dei a vitamina B e a insulina R")]
    [InlineData("Dei clonixina")]
    [InlineData("Marquei para dois médicos")]
    [InlineData("Ela teve soluço")]
    [InlineData("Dei valsartana e esomeprazol")]
    [InlineData("Ela saiu de casa assim, los, artana")]
    [InlineData("Ela saiu com los 1 artana e di, pirona")]
    [InlineData("Ela tomou a micromina 😀 ́")]
    [InlineData("")]
    public void Nao_mexe_no_que_ja_esta_certo_nem_em_outro_remedio(string heard) =>
        Assert.Equal(heard, HeardMedications.Fix(heard, Plan));
}
