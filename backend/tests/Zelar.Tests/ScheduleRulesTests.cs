using Zelar.Api.Modules.Patients;
using Zelar.Api.Modules.Shifts;

namespace Zelar.Tests;

public class ScheduleRulesTests
{
    private const string SaoPaulo = "America/Sao_Paulo";

    // 7/1/2030 é uma segunda.
    private static readonly DateOnly Monday = new(2030, 1, 7);

    [Theory]
    [MemberData(nameof(Repeats))]
    public void Repeticao_cai_nos_dias_certos(string name, int[] days)
    {
        var series = new ShiftSeries
        {
            PatientId = Guid.NewGuid(),
            CaregiverUserId = Guid.NewGuid(),
            FirstDate = Monday,
            StartTime = new(8, 0),
            DurationMinutes = 60,
            Repeat = Repeat(name),
            CreatedByUserId = Guid.NewGuid(),
            CreatedAt = default,
            GeneratedThrough = Monday,
        };

        var dates = series.DatesBetween(Monday, Monday.AddDays(6));

        Assert.Equal(days, dates.Select(date => date.DayNumber - Monday.DayNumber));
    }

    public static TheoryData<string, int[]> Repeats => new()
    {
        { "none", [0] },
        { "daily", [0, 1, 2, 3, 4, 5, 6] },
        { "weekdays", [2, 6] },
        { "12x36", [0, 2, 4, 6] },
        { "every_3_days", [0, 3, 6] },
    };

    [Fact]
    public void Janela_noturna_se_divide_pelo_dia()
    {
        var night = Window(new(22, 0), new(6, 0), [1]);
        var taken = new TimeRange(Local(7, 23), Local(8, 2));

        var gaps = Coverage.Gaps([night], [taken], Monday, Monday.AddDays(2), SaoPaulo);

        Assert.Equal(
            [new(Local(7, 22), Local(7, 23)), new(Local(8, 2), Local(8, 6))], gaps);
    }

    [Fact]
    public void Sem_janela_o_dia_todo_precisa_de_alguem()
    {
        TimeRange[] taken = [new(Local(7, 8), Local(7, 16)), new(Local(7, 10), Local(7, 12))];

        var gaps = Coverage.Gaps([], taken, Monday, Monday.AddDays(1), SaoPaulo);

        Assert.Equal([new(Local(7, 0), Local(7, 8)), new(Local(7, 16), Local(8, 0))], gaps);
    }

    [Fact]
    public void Dia_de_horario_de_verao_tem_23_horas()
    {
        var day = new DateOnly(2030, 3, 10);

        var gap = Assert.Single(Coverage.Gaps([], [], day, day.AddDays(1), "America/New_York"));

        Assert.Equal(TimeSpan.FromHours(23), gap.End - gap.Start);
    }

    private static Repeat Repeat(string name) => name switch
    {
        "daily" => new DailyRepeat(),
        "weekdays" => new WeekdaysRepeat([0, 3]),
        "12x36" => new RotationRepeat(12, 36),
        "every_3_days" => new EveryNDaysRepeat(3),
        _ => new NoRepeat(),
    };

    private static CoverageWindow Window(TimeOnly from, TimeOnly to, int[] days) =>
        new() { PatientId = Guid.NewGuid(), Days = days, From = from, To = to };

    private static DateTimeOffset Local(int day, int hour) => new(2030, 1, day, hour, 0, 0, TimeSpan.FromHours(-3));
}
