using Zelar.Api.Common;
using Zelar.Api.Modules.Records;

namespace Zelar.Api.Modules.Shifts;

/// <summary>As validações do que o responsável e o cuidador pedem na escala.</summary>
public static class ScheduleRules
{
    public static readonly TimeSpan MaxDuration = TimeSpan.FromHours(24);
    private static readonly TimeSpan RequestLifetime = TimeSpan.FromDays(2);
    private static readonly TimeSpan RequestNotice = TimeSpan.FromHours(6);
    // Quanto pode ter passado entre a tela mostrar o vago em andamento e o pedido chegar.
    private static readonly TimeSpan LateOffer = TimeSpan.FromHours(1);

    public static void Check(ShiftInput input)
    {
        CheckPeriod(input.Start, input.End);
        RecordRules.CheckLength(input.Note);
        if (!input.Repeat.IsValid)
        {
            throw RecordRules.Invalid("Confira a repetição.");
        }
    }

    public static void CheckPeriod(DateTimeOffset start, DateTimeOffset end)
    {
        if (!RecordRules.IsSupported(start.Year) || end - start < TimeSpan.FromMinutes(1) || end - start > MaxDuration)
        {
            throw RecordRules.Invalid("Confira o início e o fim: um turno vai até 24 horas.");
        }
    }

    /// <summary>Na edição, "só este" sai da série.</summary>
    public static ShiftInput ForScope(ShiftInput input, Shift edited, Scope scope) =>
        edited.SeriesId is not null && scope == Scope.This
            ? input with { Repeat = new NoRepeat(), Until = null }
            : input;

    /// <summary>Um turno iniciado ou que já passou não muda.</summary>
    public static bool IsLocked(Shift shift, DateTimeOffset now) => shift.StartedAt is not null || shift.PlannedEnd <= now;

    /// <summary>O pedido para um vago que já começou e ainda não acabou.</summary>
    public static bool IsOngoing(TimeRange period, DateTimeOffset now) =>
        period.Start <= now && period.Start >= now - LateOffer && period.End > now;

    /// <summary>Em 2 dias ou 6 h antes do início, o que vier primeiro (contrato 5.8).</summary>
    public static DateTimeOffset RequestExpiry(DateTimeOffset createdAt, DateTimeOffset start)
    {
        var byAge = createdAt + RequestLifetime;
        var byStart = start - RequestNotice;
        return byAge < byStart ? byAge : byStart;
    }

    public static ApiError Locked() =>
        new(409, "shift_locked", "Este turno já começou, passou ou foi cancelado.");

    public static ApiError Overlap() => RecordRules.Invalid("Essa pessoa já está escalada nesse horário.");
}
