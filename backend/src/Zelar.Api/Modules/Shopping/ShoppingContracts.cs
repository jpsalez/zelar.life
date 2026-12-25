using System.Text.Json.Serialization;
using Zelar.Api.Common;

namespace Zelar.Api.Modules.Shopping;

/// <summary>O item novo, das telas, da fila ou do assistente. "Está acabando" manda o remédio do plano.</summary>
/// <param name="CreatedAt">A hora do lançamento no aparelho; sem ela, a do servidor.</param>
public record SupplyDraft(
    Guid Id, string Title, string? Quantity = null, string? Notes = null, bool Urgent = false,
    Guid? MedicationId = null, DateTimeOffset? CreatedAt = null);

public record SupplyChange(
    string Title, bool Urgent, uint Version, string? Quantity = null, string? Notes = null);

public enum SupplyAction
{
    Claim,
    Complete,
}

/// <summary>"Eu compro" ou "Chegou" feitos sem internet, com a hora do toque.</summary>
public record QueuedSupplyAction(Guid Id, SupplyAction Action, DateTimeOffset At);

public record SupplyClaim(Guid Id, string Name, DateTimeOffset At);

public record SupplyAuthor(Guid Id, string Name, AuditVia Via);

/// <summary>O <c>Supply</c> da spec 13.</summary>
/// <param name="AlreadyListed">O nome já estava na lista: este é o item que existia.</param>
public record SupplyResponse(
    Guid Id, Guid PatientId, string Title,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Quantity,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Notes,
    bool Urgent,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] Guid? MedicationId,
    ShoppingStatus Status,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] SupplyClaim? ClaimedBy,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] SupplyClaim? DoneBy,
    SupplyAuthor CreatedBy, DateTimeOffset CreatedAt, uint Version,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] bool AlreadyListed = false);
