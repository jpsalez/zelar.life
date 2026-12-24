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

    /// <summary>Até a 4.1 os avisos só registram a chamada, com ids e sem dado de saúde.</summary>
    public static Task CareRecordedAsync(
        ZelarDbContext database, CareNotice notice, Guid patientId, Guid recordId,
        CancellationToken cancellationToken)
    {
        Log(database, notice.ToString(), patientId, recordId);
        return Task.CompletedTask;
    }

    /// <summary>Um cuidador começou um turno que não estava na escala (contrato 5.2).</summary>
    public static Task UnscheduledShiftAsync(
        ZelarDbContext database, Guid patientId, Guid shiftId, CancellationToken cancellationToken)
    {
        Log(database, "UnscheduledShift", patientId, shiftId);
        return Task.CompletedTask;
    }

    public static Task ShiftDeclinedAsync(
        ZelarDbContext database, Guid patientId, Guid shiftId, CancellationToken cancellationToken)
    {
        Log(database, "ShiftDeclined", patientId, shiftId);
        return Task.CompletedTask;
    }

    public static Task ShiftRequestedAsync(
        ZelarDbContext database, Guid patientId, Guid requestId, CancellationToken cancellationToken)
    {
        Log(database, "ShiftRequested", patientId, requestId);
        return Task.CompletedTask;
    }

    public static Task ShiftRequestAnsweredAsync(
        ZelarDbContext database, Guid patientId, Guid requestId, CancellationToken cancellationToken)
    {
        Log(database, "ShiftRequestAnswered", patientId, requestId);
        return Task.CompletedTask;
    }

    private static void Log(ZelarDbContext database, string notice, Guid patientId, Guid entityId) =>
        database.GetService<ILoggerFactory>().CreateLogger(nameof(Notifier))
            .LogInformation("{Notice} {PatientId} {EntityId}", notice, patientId, entityId);
}
