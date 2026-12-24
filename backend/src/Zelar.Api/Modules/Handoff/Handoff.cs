using System.Text.Json.Serialization;

namespace Zelar.Api.Modules.Handoff;

public enum PendingKind
{
    Task,
    Question,
}

public enum Decision
{
    Pass,
    [JsonStringEnumMemberName("wontDo")]
    WontDo,
}

public record PendingDecision(
    string PendingId, Decision Decision,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Reason = null);

public record PendingItem(
    string Id, string Title, DateTimeOffset DueAt, PendingKind Kind,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] PendingDecision? Decision = null);

public record UpcomingItem(string Time, string Title);

/// <summary>Uma por turno, gravada quando ele termina. O rascunho não é gravado.</summary>
public class Handoff
{
    /// <summary>Vem do aparelho quando uma pessoa encerra o turno.</summary>
    public required Guid Id { get; init; }
    public required Guid PatientId { get; init; }
    public required Guid ShiftId { get; init; }
    public required Guid FromUserId { get; init; }

    /// <summary>O próximo escalado; sem ele, a passagem vai para o responsável.</summary>
    public Guid? ToUserId { get; set; }
    public required DateTimeOffset ShiftStart { get; init; }
    public DateTimeOffset ShiftEnd { get; set; }
    public string OriginalSummary { get; set; } = "";
    public string Summary { get; set; } = "";
    public Guid? SummaryEditedByUserId { get; set; }
    public string? Note { get; set; }
    public PendingItem[] Pending { get; set; } = [];
    public UpcomingItem[] Upcoming { get; set; } = [];
    public DateTimeOffset SentAt { get; set; }
    public DateTimeOffset ReceivedAt { get; set; }
    public Guid? ClosedByUserId { get; set; }
    public bool ClosedBySystem { get; init; }
    public uint Version { get; set; }
}

public class HandoffAck
{
    public required Guid HandoffId { get; init; }
    public required Guid UserId { get; init; }

    /// <summary>Hora do aparelho.</summary>
    public required DateTimeOffset ReadAt { get; init; }
    public required DateTimeOffset ReceivedAt { get; init; }
}
