using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using Zelar.Api.Common;
using Zelar.Api.Data;
using Zelar.Api.Modules.Patients;
using Zelar.Api.Modules.Team;

namespace Zelar.Api.Modules.Assistant;

/// <summary>Com o que uma ferramenta de nível 2 grava, já com o paciente travado.</summary>
/// <param name="NewId">O da entidade, se a ferramenta criar uma.</param>
public record Writing(Guid NewId, Patient Patient, Role[] Roles, DateTimeOffset Now);

/// <summary>O que foi gravado. <paramref name="After"/> nunca leva texto de relato.</summary>
/// <param name="AuditAction">Nulo quando o módulo dono já audita.</param>
/// <param name="Before">Como estava o que já existia, só para a auditoria.</param>
/// <param name="LateMinutes">Atraso sem motivo dado, para o modelo perguntar.</param>
public record Change(
    string? AuditAction, string EntityType, Guid EntityId, JsonNode? After = null, JsonNode? Before = null,
    int? LateMinutes = null);

/// <summary>As gravações do assistente: a mudança, a auditoria e a ação na mesma transação, uma vez só.</summary>
public class AgentWrites(ZelarDbContext database, TimeProvider clock)
{
    private static readonly TimeSpan UndoWindow = TimeSpan.FromHours(24);

    public async Task<ToolOutcome> SaveAsync(
        ToolCall call, string tool, Func<Writing, CancellationToken, Task<Change>> write,
        CancellationToken cancellationToken)
    {
        await using var transaction = await database.Database.BeginTransactionAsync(cancellationToken);
        var (patient, roles, _) = await PatientAccess.LockToRecordAsync(
            database, call.UserId, call.PatientId, null, cancellationToken);
        var id = IdOf(call, tool);
        var action = await database.AgentActions.FindAsync([id], cancellationToken);
        int? late = null;
        if (action is null)
        {
            var writing = new Writing(id, patient, roles, clock.GetUtcNow());
            var change = await write(writing, cancellationToken);
            late = change.LateMinutes;
            action = Add(call, tool, writing, change);
            await database.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        }

        // Já gravado: o prazo do turno não pode esconder o cartão.
        var card = await SavedCards.OfAsync(database, action, patient.TimeZone, CancellationToken.None);
        var result = new
        {
            id = action.EntityId,
            card.Title,
            card.Detail,
            atrasoMinutos = late,
            perguntarMotivo = late is null ? (bool?)null : true,
        };
        return new(JsonSerializer.Serialize(result, ModelRequest.Readable)) { Saved = card };
    }

    /// <summary>Os cartões do que a mensagem já gravou, para um reenvio depois de o turno se perder.</summary>
    public async Task<Saved[]> CardsOfAsync(
        Guid patientId, Guid userId, Guid messageId, CancellationToken cancellationToken)
    {
        var actions = await database.AgentActions.AsNoTracking()
            .Where(action => action.MessageId == messageId && action.PatientId == patientId
                && action.UserId == userId && action.Level == 2)
            .OrderBy(action => action.Seq)
            .ToListAsync(cancellationToken);
        if (actions.Count == 0)
        {
            return [];
        }

        var timeZone = await database.Patients.Where(patient => patient.Id == patientId)
            .Select(patient => patient.TimeZone)
            .SingleAsync(cancellationToken);
        var cards = new List<Saved>();
        foreach (var action in actions)
        {
            cards.Add(await SavedCards.OfAsync(database, action, timeZone, cancellationToken));
        }

        return [.. cards];
    }

    private AgentAction Add(ToolCall call, string tool, Writing writing, Change change)
    {
        var action = new AgentAction
        {
            Id = writing.NewId,
            PatientId = call.PatientId,
            UserId = call.UserId,
            MessageId = call.MessageId,
            Tool = tool,
            Level = 2,
            EntityType = change.EntityType,
            EntityId = change.EntityId,
            After = change.After?.ToJsonString(ApiJson.Options),
            CreatedAt = writing.Now,
            UndoUntil = writing.Now + UndoWindow,
        };
        database.Add(action);
        if (change.AuditAction is { } auditAction)
        {
            database.AddAudit(
                call.PatientId, call.UserId, auditAction, change.EntityType, change.EntityId, writing.Now,
                change.Before, change.After, AuditVia.Assistant);
        }

        return action;
    }

    private static Guid IdOf(ToolCall call, string tool) =>
        new(SHA256.HashData(Encoding.UTF8.GetBytes($"{call.MessageId}:{tool}:{call.Position}")).AsSpan(0, 16));
}
