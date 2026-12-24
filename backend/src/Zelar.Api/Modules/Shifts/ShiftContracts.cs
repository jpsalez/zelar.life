namespace Zelar.Api.Modules.Shifts;

public record StartShiftRequest(Guid Id, DateTimeOffset StartedAt, DateTimeOffset CreatedAt);

public record EndShiftRequest(DateTimeOffset EndedAt, DateTimeOffset CreatedAt);

public enum ShiftStatus
{
    Scheduled,
    AwaitingConfirmation,
    NotStarted,
    InProgress,
    Done,
    Canceled,
}

/// <summary>O id é o da conta; o nome, só o primeiro.</summary>
public record ShiftCaregiver(Guid Id, string Name);

/// <summary>Sem horário previsto (fora da escala), começa na hora real e o fim fica em aberto.</summary>
public record ShiftResponse(
    Guid Id, Guid PatientId, ShiftCaregiver Caregiver, DateTimeOffset Start, DateTimeOffset? End,
    ShiftStatus Status, DateTimeOffset? StartedAt, DateTimeOffset? EndedAt, bool AutoClosed, bool Unscheduled,
    uint Version)
{
    private static readonly TimeSpan LateStart = TimeSpan.FromMinutes(30);

    public static ShiftResponse From(Shift shift, string userName, DateTimeOffset now) => new(
        shift.Id, shift.PatientId, new(shift.UserId, userName.Split(' ', StringSplitOptions.RemoveEmptyEntries)[0]),
        shift.PlannedStart ?? shift.StartedAt!.Value, shift.PlannedEnd, StatusOf(shift, now), shift.StartedAt,
        shift.EndedAt, shift.AutoClosed, shift.Unscheduled, shift.Version);

    private static ShiftStatus StatusOf(Shift shift, DateTimeOffset now) => shift switch
    {
        { CanceledAt: not null } => ShiftStatus.Canceled,
        { EndedAt: not null } => ShiftStatus.Done,
        { StartedAt: not null } => ShiftStatus.InProgress,
        _ when shift.PlannedStart + LateStart < now => ShiftStatus.NotStarted,
        { ConfirmedAt: null } => ShiftStatus.AwaitingConfirmation,
        _ => ShiftStatus.Scheduled,
    };
}
