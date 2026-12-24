using System.Text.Json.Serialization;
using Zelar.Api.Modules.Handoff;

namespace Zelar.Api.Modules.Shifts;

public record StartShiftRequest(Guid Id, DateTimeOffset StartedAt, DateTimeOffset CreatedAt);

public record EndShiftRequest(DateTimeOffset EndedAt, DateTimeOffset CreatedAt, HandoffInput? Handoff = null);

/// <summary>A passagem falta nos turnos encerrados antes de ela existir.</summary>
public record EndShiftResponse(ShiftResponse Shift, HandoffResponse? Handoff);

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
public record ShiftCaregiver(Guid Id, string Name)
{
    public static ShiftCaregiver From(Guid userId, string fullName) => new(userId, FirstName(fullName));

    public static string FirstName(string fullName) =>
        fullName.Split(' ', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault() ?? "";
}

/// <summary>Sem horário previsto (fora da escala), começa na hora real e o fim fica em aberto.</summary>
public record ShiftResponse(
    Guid Id, Guid PatientId, ShiftCaregiver Caregiver, DateTimeOffset Start, DateTimeOffset? End,
    ShiftStatus Status, DateTimeOffset? StartedAt, DateTimeOffset? EndedAt, bool AutoClosed, bool Unscheduled,
    Guid? SeriesId, Repeat Repeat, DateOnly? Until, string? Note, bool AgreementOnFile, uint Version)
{
    private static readonly TimeSpan LateStart = TimeSpan.FromMinutes(30);

    /// <summary>Só a agenda do cuidador, que junta pacientes, precisa do nome.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? PatientName { get; init; }

    public static ShiftResponse From(Shift shift, string userName, ShiftSeries? series, DateTimeOffset now) => new(
        shift.Id, shift.PatientId, ShiftCaregiver.From(shift.UserId, userName),
        shift.PlannedStart ?? shift.StartedAt!.Value, shift.PlannedEnd, StatusOf(shift, now), shift.StartedAt,
        shift.EndedAt, shift.AutoClosed, shift.Unscheduled, shift.SeriesId, series?.Repeat ?? new NoRepeat(),
        series?.Until, shift.Note, shift.AgreementOnFile, shift.Version);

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
