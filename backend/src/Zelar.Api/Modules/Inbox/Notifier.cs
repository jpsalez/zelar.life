using Microsoft.EntityFrameworkCore.Infrastructure;
using Zelar.Api.Data;

namespace Zelar.Api.Modules.Inbox;

public enum CareNotice
{
    MedicationNotDone,
    Incident,
    PossibleDoubleDose,
    OverLimit,
    PlanChanged,
}

/// <summary>Os avisos chegam na tarefa 4.1; quem os gera já chama daqui, na própria transação.</summary>
public static class Notifier
{
    public static Task MedicationChangedAsync(
        ZelarDbContext database, Guid patientId, Guid planItemId, CancellationToken cancellationToken) =>
        Task.CompletedTask;

    /// <summary>Até a 4.1 só registra a chamada, com ids e sem dado de saúde.</summary>
    public static Task CareRecordedAsync(
        ZelarDbContext database, CareNotice notice, Guid patientId, Guid recordId,
        CancellationToken cancellationToken)
    {
        database.GetService<ILoggerFactory>().CreateLogger(nameof(Notifier))
            .LogInformation("{Notice} {PatientId} {RecordId}", notice, patientId, recordId);
        return Task.CompletedTask;
    }
}
