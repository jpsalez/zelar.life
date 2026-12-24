using Zelar.Api.Data;
using Zelar.Api.Modules.Shifts;

namespace Zelar.Api.Modules.Handoff;

/// <summary>A passagem chega na tarefa 3.3; quem encerra um turno já chama daqui, na própria transação.</summary>
public static class HandoffRules
{
    public static Task CloseAsync(ZelarDbContext database, Shift shift, CancellationToken cancellationToken) =>
        Task.CompletedTask;
}
