namespace Zelar.Api.Modules.Shifts;

public enum CancelReason
{
    Removed,
    Declined,
    MemberLeft,
    Replaced,
}

public class Shift
{
    /// <summary>Garante um turno em andamento por pessoa, em todos os pacientes (contrato 5.3).</summary>
    public const string ActiveIndex = "IX_Shifts_UserId_Active";

    /// <summary>Vem do aparelho quando o turno começa fora da escala.</summary>
    public required Guid Id { get; init; }
    public required Guid PatientId { get; init; }
    public required Guid UserId { get; init; }

    /// <summary>O dia do início, no fuso do paciente: o noturno pertence a ele.</summary>
    public required DateOnly LocalDate { get; init; }
    public Guid? SeriesId { get; init; }
    public DateTimeOffset? PlannedStart { get; init; }
    public DateTimeOffset? PlannedEnd { get; init; }
    public DateTimeOffset? StartedAt { get; set; }
    public DateTimeOffset? EndedAt { get; set; }
    public DateTimeOffset? StartCreatedAt { get; set; }

    /// <summary>Só existe depois do fim informado por uma pessoa, não no encerramento automático.</summary>
    public DateTimeOffset? EndCreatedAt { get; set; }
    public DateTimeOffset? StartReceivedAt { get; set; }
    public DateTimeOffset? EndReceivedAt { get; set; }

    /// <summary>O id que o aparelho mandou ao iniciar um turno que já estava na escala.</summary>
    public Guid? StartRequestId { get; set; }
    public DateTimeOffset? ConfirmedAt { get; set; }
    public DateTimeOffset? CanceledAt { get; set; }
    public CancelReason? CancelReason { get; set; }
    public bool AgreementOnFile { get; init; }
    public string? Note { get; init; }
    public bool Unscheduled { get; init; }
    public bool AutoClosed { get; set; }
    public bool CheckTime { get; set; }
    public required DateTimeOffset UpdatedAt { get; set; }
    public uint Version { get; set; }

    /// <summary>O horário que o turno ocupa: o previsto ou, fora da escala, o real (em aberto vai até agora).</summary>
    public TimeRange PeriodAt(DateTimeOffset now) => new(PlannedStart ?? StartedAt!.Value, PlannedEnd ?? EndedAt ?? now);
}

public static class ShiftFilters
{
    public static IQueryable<Shift> Active(this IQueryable<Shift> shifts) =>
        shifts.Where(shift => shift.StartedAt != null && shift.EndedAt == null);

    /// <summary>Os não cancelados que tocam o intervalo.</summary>
    public static IQueryable<Shift> Within(this IQueryable<Shift> shifts, TimeRange range) =>
        shifts.Where(shift => shift.CanceledAt == null && (shift.PlannedStart ?? shift.StartedAt) < range.End
            && ((shift.PlannedEnd ?? shift.EndedAt) == null || (shift.PlannedEnd ?? shift.EndedAt) > range.Start));
}
