using System.Text.Json.Serialization;
using Zelar.Api.Modules.Plan;
using Zelar.Api.Modules.Records;
using Zelar.Api.Modules.Team;

namespace Zelar.Api.Modules.Handoff;

/// <summary>O que quem encerra o turno escreve e decide.</summary>
public record HandoffInput(
    Guid Id, string? Summary = null, string? Note = null, PendingDecision[]? Decisions = null);

/// <summary>Quem encerra o turno; nulo quando é o sistema.</summary>
/// <param name="DeviceEndedAt">O fim como o aparelho informou, sem o limite da hora do servidor.</param>
public record HandoffClosing(
    Guid UserId, Role[] Roles, DateTimeOffset EndedAt, DateTimeOffset DeviceEndedAt, DateTimeOffset CreatedAt,
    HandoffInput? Input, RecordOrigin Origin);

public record HandoffAudioResponse(Guid Id, int Seconds, DateTimeOffset CreatedAt)
{
    public static HandoffAudioResponse From(HandoffAudio audio) => new(audio.Id, audio.Seconds, audio.CreatedAt);
}

public record HandoffNoteResponse(Guid Id, string Text, DateTimeOffset CreatedAt);

/// <summary><c>ReadAt</c> e as confirmações das mudanças são de quem pede.</summary>
public record HandoffResponse(
    Guid Id, Guid PatientId, string From, string? To, DateTimeOffset ShiftStart, DateTimeOffset ShiftEnd,
    string Summary,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? OriginalSummary,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? SummaryEditedBy,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Note,
    HandoffAudioResponse[] Audios, HandoffNoteResponse[] Notes,
    PendingItem[] Pending, PlanChange[] PlanChanges, UpcomingItem[] Upcoming,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] DateTimeOffset? ReadAt,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? ClosedBy,
    bool ClosedBySystem);

public record HandoffPage(HandoffResponse[] Items, Guid? NextCursor);

public record HandoffReadRequest(DateTimeOffset ReadAt);

/// <summary>O "Li e assumo" pela fila do aparelho.</summary>
public record QueuedHandoffRead(Guid Id, DateTimeOffset ReadAt);

public record ExportedHandoff(HandoffResponse Handoff, ExportedHandoffRead[] Reads);

public record ExportedHandoffRead(string By, DateTimeOffset ReadAt);
