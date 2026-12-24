using System.Text;

namespace Zelar.Api.Modules.Inbox;

/// <summary>
/// Um SMS só: até 160 caracteres do alfabeto GSM-7. Um acento fora dele reduz o limite a 70 e cobra em dobro.
/// </summary>
public static class SmsText
{
    private const int MaxLength = 160;
    private const string Punctuation = " .,:;!?'()-/&";

    public static string UnansweredEmergency(string nickname, string time)
    {
        var message = $": emergencia as {time} sem resposta. Abra o Zelar ou ligue.";
        // Decompor separa a letra do acento, que sai no filtro.
        var plain = string.Concat(nickname.Normalize(NormalizationForm.FormD)
                .Where(character => char.IsAsciiLetterOrDigit(character) || Punctuation.Contains(character)))
            .Trim();
        var name = plain.Length == 0 ? "Paciente" : plain[..Math.Min(plain.Length, MaxLength - message.Length)];
        return name + message;
    }
}
