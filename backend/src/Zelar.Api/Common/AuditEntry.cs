using System.Text.Json;
using Zelar.Api.Data;

namespace Zelar.Api.Common;

public enum AuditVia
{
    Form,
    Assistant,
    System,
}

/// <summary>Adicionada ao mesmo SaveChanges da alteração que descreve.</summary>
public class AuditEntry
{
    public Guid Id { get; init; } = Guid.CreateVersion7();
    public required Guid PatientId { get; init; }
    public Guid? ActorUserId { get; init; }
    public required AuditVia Via { get; init; }
    public required string Action { get; init; }
    public required string EntityType { get; init; }
    public required Guid EntityId { get; init; }
    public string? Before { get; init; }
    public string? After { get; init; }
    public required DateTimeOffset At { get; init; }
}

public static class Audit
{
    /// <summary>Registra o que a pessoa fez, pelo caminho do contexto se não for dito outro; quem chama grava.</summary>
    public static void AddAudit(
        this ZelarDbContext database, Guid patientId, Guid userId, string action, string entityType, Guid entityId,
        DateTimeOffset at, object? before = null, object? after = null, AuditVia? via = null) =>
        database.Add(new AuditEntry
        {
            PatientId = patientId,
            ActorUserId = userId,
            Via = via ?? database.Via,
            Action = action,
            EntityType = entityType,
            EntityId = entityId,
            Before = Serialize(before),
            After = Serialize(after),
            At = at,
        });

    private static string? Serialize(object? value) =>
        value is null ? null : JsonSerializer.Serialize(value, ApiJson.Options);
}
