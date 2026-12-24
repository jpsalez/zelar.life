using Microsoft.EntityFrameworkCore;
using Npgsql;
using Zelar.Api.Data;

namespace Zelar.Api.Common;

/// <summary>Identificadores criados no aparelho.</summary>
public static class ClientIds
{
    public static ApiError InUse() => new(409, "id_in_use", "Não foi possível usar este identificador.");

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
