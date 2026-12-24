using Zelar.Api.Data;

namespace Zelar.Api.Modules.Shifts;

/// <summary>Os turnos chegam na tarefa 3.1; até lá ninguém está em turno.</summary>
public static class ShiftRules
{
    public static Task<bool> IsOnShiftAsync(
        ZelarDbContext database, Guid userId, Guid patientId, DateTimeOffset at,
        CancellationToken cancellationToken) => Task.FromResult(false);
}
