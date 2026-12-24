using System.ComponentModel.DataAnnotations;
using Microsoft.EntityFrameworkCore;
using Zelar.Api.Common;
using Zelar.Api.Data;

namespace Zelar.Api.Modules.Assistant;

/// <summary>Versão 0: nada guardado.</summary>
public record MemoryBody([property: StringLength(MemoryRules.MaxLength)] string Text, uint Version);

public static class MemoryRules
{
    public const int MaxLength = 2000;

    public static async Task<MemoryBody> ReadAsync(
        ZelarDbContext database, Guid patientId, CancellationToken cancellationToken) =>
        Body(await FindAsync(database, patientId, cancellationToken));

    /// <summary>
    /// Texto vazio apaga, mesmo sem consentimento. Repetir o texto que já está guardado não muda nada.
    /// </summary>
    public static async Task<MemoryBody> SaveAsync(
        ZelarDbContext database, Guid userId, Guid patientId, MemoryBody request, DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        await using var transaction = await database.BeginOrJoinAsync(cancellationToken);
        await PatientAccess.LockAsync(database, userId, patientId, Permission.Edit, cancellationToken);
        var text = request.Text.Trim();
        if (text.Length > 0)
        {
            await PatientAccess.RequireConsentAsync(database, patientId, cancellationToken);
        }

        var memory = await FindAsync(database, patientId, cancellationToken);
        var before = Body(memory);
        if (text == before.Text)
        {
            return before;
        }

        if (request.Version != before.Version)
        {
            throw new ApiError(
                409, "conflict", "Alguém alterou este texto antes de você. Confira e tente de novo.", before);
        }

        if (text.Length == 0)
        {
            database.Remove(memory!);
            memory = null;
        }
        else if (memory is null)
        {
            memory = new() { PatientId = patientId, Text = text, UpdatedBy = userId, UpdatedAt = now };
            database.Add(memory);
        }
        else
        {
            (memory.Text, memory.UpdatedBy, memory.UpdatedAt) = (text, userId, now);
        }

        database.AddAudit(
            patientId, userId, memory is null ? "delete" : "update", nameof(PatientMemory), patientId, now,
            new { before.Text }, memory is null ? null : new { memory.Text });
        await database.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return Body(memory);
    }

    private static Task<PatientMemory?> FindAsync(
        ZelarDbContext database, Guid patientId, CancellationToken cancellationToken) =>
        database.PatientMemories.SingleOrDefaultAsync(
            entity => entity.PatientId == patientId, cancellationToken);

    private static MemoryBody Body(PatientMemory? memory) => new(memory?.Text ?? "", memory?.Version ?? 0);
}
