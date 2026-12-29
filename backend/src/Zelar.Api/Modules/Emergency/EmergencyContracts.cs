using System.Text.Json.Serialization;
using Zelar.Api.Modules.Plan;

namespace Zelar.Api.Modules.Emergency;

public record CloseEmergencyRequest(EmergencyOutcome Outcome, DateTimeOffset? At = null);

/// <summary>Só o id, a origem e a hora são exigidos: nada secundário pode impedir um disparo.</summary>
public record TriggerEmergencyRequest(
    Guid Id, EmergencySource Source, DateTimeOffset StartedAt, string? Reason = null,
    CloseEmergencyRequest? Closed = null);

public record RespondEmergencyRequest(EmergencyAction Action, DateTimeOffset? At = null);

public record ResponderView(string Name, EmergencyAction Action, DateTimeOffset At);

public record NotifiedView(
    string Name,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] DateTimeOffset? SeenAt);

public record ClosureView(EmergencyOutcome Outcome, string By, DateTimeOffset At);

public record EmergencyView(
    Guid Id, Guid PatientId, string Reason, EmergencySource Source, string TriggeredBy, DateTimeOffset StartedAt,
    DateTimeOffset ReceivedAt, bool CheckClock, DateTimeOffset RangAt, bool Ringing, ResponderView[] Responders,
    NotifiedView[] Notified,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] DateTimeOffset? EscalatedAt,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] ClosureView? Closed,
    bool NobodyNotified, bool EmailFailed, bool IsMine, bool CanRespond, bool CanClose, bool CanMarkMistake);

public record EmergencySheetData(
    string Address, string[] Allergies, string[] Medications, ContactResponse[] Contacts);

public record ExportedResponse(
    string Name, EmergencyAction Action, DateTimeOffset At, DateTimeOffset ReceivedAt);

public record ExportedEmergency(
    Guid Id, string TriggeredBy, string Reason, EmergencySource Source, DateTimeOffset StartedAt,
    DateTimeOffset ReceivedAt, bool CheckClock, DateTimeOffset? EscalatedAt, DateTimeOffset? ClosedAt,
    string? ClosedBy, EmergencyOutcome? Outcome, Guid? MergedIntoId, ExportedResponse[] Responses);
