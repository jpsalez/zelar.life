using Zelar.Api.Data;

namespace Zelar.Api.Modules.Inbox;

/// <summary>Os avisos chegam na tarefa 4.1; quem os gera já chama daqui, na própria transação.</summary>
public static class Notifier
{
    public static Task MedicationChangedAsync(
        ZelarDbContext database, Guid patientId, Guid planItemId, CancellationToken cancellationToken) =>
        Task.CompletedTask;
}
