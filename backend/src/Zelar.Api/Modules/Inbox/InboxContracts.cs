using System.Text.Json.Serialization;

namespace Zelar.Api.Modules.Inbox;

/// <param name="Count">Quantos itens iguais este representa, a partir de 3; eles vêm em <c>Children</c>.</param>
public record InboxItemResponse(
    Guid Id, Guid PatientId, InboxKind Kind, string Title, string Detail, DateTimeOffset HappenedAt,
    DateTimeOffset CreatedAt, bool Read, bool Pending, bool Alert, InboxAction[] Actions, string SubjectId,
    string Link,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? RequestId,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Outcome,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] int? Count = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] InboxItemResponse[]? Children = null);

public record PendingCount(int Count);

public record InboxActionRequest(InboxAction Action, string? Text = null);

public record ExportedInboxItem(
    string To, InboxKind Kind, string Title, string Detail, DateTimeOffset CreatedAt, DateTimeOffset? ReadAt,
    DateTimeOffset? ResolvedAt, string? Outcome);
