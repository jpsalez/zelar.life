using Microsoft.EntityFrameworkCore;
using Zelar.Api.Data;
using Zelar.Api.Modules.Patients;

namespace Zelar.Api.Jobs;

public static class PatientJobs
{
    /// <summary>
    /// Um paciente por transação, travado, e gravado ao fim. A falha em um não impede os demais.
    /// </summary>
    public static async Task ForEachAsync(
        ZelarDbContext database, IQueryable<Guid> patientIds, ILogger logger, Func<Patient, Task> action,
        CancellationToken cancellationToken)
    {
        foreach (var patientId in await patientIds.Distinct().ToListAsync(cancellationToken))
        {
            try
            {
                await using var transaction = await database.Database.BeginTransactionAsync(cancellationToken);
                await action(await PatientEndpoints.LockPatientAsync(database, patientId, cancellationToken));
                await database.SaveChangesAsync(cancellationToken);
                await transaction.CommitAsync(cancellationToken);
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                logger.LogError("Falha nas tarefas agendadas do paciente {PatientId}", patientId);
                database.ChangeTracker.Clear();
            }
        }
    }
}
