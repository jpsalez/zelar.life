using Microsoft.EntityFrameworkCore;
using Npgsql;
using Zelar.Api.Data;

namespace Zelar.Api.Common;

/// <summary>Identificadores criados no aparelho.</summary>
public static class ClientIds
{
    public const string InUseCode = "id_in_use";

    public static ApiError InUse() => new(409, InUseCode, "Não foi possível usar este identificador.");

    /// <summary>O id que o aparelho mandou ao criar, ou um novo.</summary>
    public static Guid OrNew(Guid? id) => id == Guid.Empty
        ? throw new ApiError(400, "validation", "Confira os dados enviados.")
        : id ?? Guid.CreateVersion7();

    /// <summary>
    /// Se esta pessoa já criou algo com este id neste paciente: o reenvio depois de uma resposta perdida devolve o
    /// que existe. Vale a auditoria da criação, que toda entidade tem, mesmo as que não guardam quem as criou.
    /// </summary>
    /// <param name="entityType">O id só vale dentro do tipo: outras entidades também nascem com id do aparelho.</param>
    public static async Task<bool> WasCreatedAsync(
        this ZelarDbContext database, Guid patientId, Guid userId, string entityType, Guid? id,
        CancellationToken cancellationToken)
    {
        if (id is null)
        {
            return false;
        }

        var creation = await database.AuditEntries
            .Where(entry => entry.EntityId == id && entry.EntityType == entityType && entry.Action == "create")
            // Um id apagado pode ter sido criado de novo: vale a criação mais recente.
            .OrderByDescending(entry => entry.At)
            .Select(entry => new { entry.PatientId, entry.ActorUserId })
            .FirstOrDefaultAsync(cancellationToken);
        if (creation is null)
        {
            return false;
        }

        return creation.PatientId == patientId && creation.ActorUserId == userId ? true : throw InUse();
    }

    /// <summary>
    /// O mesmo id enviado ao mesmo tempo em dois pacientes, que a trava não serializa, esbarra na chave primária.
    /// </summary>
    public static async Task SaveNewAsync(
        this ZelarDbContext database, string primaryKey, CancellationToken cancellationToken)
    {
        try
        {
            await database.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException exception)
            when (exception.InnerException is PostgresException { ConstraintName: var constraint }
                && constraint == primaryKey)
        {
            throw InUse();
        }
    }
}
