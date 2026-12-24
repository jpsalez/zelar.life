using System.Security.Claims;
using Zelar.Api.Common;
using Zelar.Api.Data;
using Zelar.Api.Modules.Auth;
using Zelar.Api.Modules.Patients;

namespace Zelar.Api.Modules.Assistant;

public static class MemoryEndpoints
{
    public static void MapMemory(this IEndpointRouteBuilder api)
    {
        var patient = api.MapGroup("/patients/{patientId:guid}");
        patient.MapGet("/memory", GetAsync).Requires(Permission.View);
        patient.MapPut("/memory", PutAsync).Requires(Permission.Edit);
    }

    /// <summary>É parte da ficha: a leitura fica na auditoria.</summary>
    private static async Task<MemoryBody> GetAsync(
        Guid patientId, ClaimsPrincipal principal, ZelarDbContext database, TimeProvider clock,
        CancellationToken cancellationToken)
    {
        var memory = await MemoryRules.ReadAsync(database, patientId, cancellationToken);
        database.AddAudit(
            patientId, principal.UserId(), "view", nameof(Patient), patientId, clock.GetUtcNow());
        await database.SaveChangesAsync(cancellationToken);
        return memory;
    }

    private static Task<MemoryBody> PutAsync(
        Guid patientId, MemoryBody request, ClaimsPrincipal principal, ZelarDbContext database, TimeProvider clock,
        CancellationToken cancellationToken) =>
        MemoryRules.SaveAsync(
            database, principal.UserId(), patientId, request, clock.GetUtcNow(), cancellationToken);
}
