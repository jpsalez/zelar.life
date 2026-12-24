using System.Globalization;
using Zelar.Api.Modules.Plan;
using Zelar.Api.Modules.Shifts;

namespace Zelar.Api.Modules.Assistant.Tools;

/// <summary>A repetição e os avisos de jornada no cartão da escala.</summary>
public static class ScheduleCardText
{
    /// <returns>Nulo se não repete.</returns>
    public static string? Of(Repeat repeat, DateOnly? until)
    {
        var text = repeat switch
        {
            DailyRepeat => "repete todos os dias",
            WeekdaysRepeat { Days: var days } when repeat.IsValid =>
                $"repete às {PlanText.JoinList([.. days.Select(day => PlanText.WeekdayNames[day])])}",
            EveryNDaysRepeat every => $"repete a cada {every.Every} dias",
            RotationRepeat rotation => $"repete em {rotation.HoursOn}x{rotation.HoursOff}",
            _ => null,
        };
        return text is null || until is null
            ? text
            : $"{text} até {until.Value.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture)}";
    }

    public static string Of(ShiftWarning warning) => warning switch
    {
        ShiftWarning.ShortRest => "aviso: menos de 11 h de descanso",
        ShiftWarning.RotationWithoutAgreement => "aviso: 12x36 sem acordo escrito",
        ShiftWarning.Over44Hours => "aviso: mais de 44 h na semana",
        _ => "aviso: há outra pessoa no mesmo horário",
    };
}
