using Microsoft.EntityFrameworkCore;
using Zelar.Api.Data;
using Zelar.Api.Modules.Patients;
using Zelar.Api.Modules.Team;

namespace Zelar.Api.Common;

public enum Permission
{
    View,
    Edit,
    ManageData,
}

/// <summary>Único ponto de autorização por paciente.</summary>
public static class PatientAccess
{
    /// <summary>Sem vínculo ativo responde 404, para não revelar que o paciente existe.</summary>
    public static async Task<Membership> RequireAsync(
        ZelarDbContext database, Guid userId, Guid patientId, Permission permission,
        CancellationToken cancellationToken)
    {
        var membership = await database.Memberships.SingleOrDefaultAsync(
            entity => entity.UserId == userId && entity.PatientId == patientId && entity.RemovedAt == null,
            cancellationToken)
            ?? throw new ApiError(404, "not_found", "Não encontrado.");
        if (permission != Permission.View && !membership.Roles.Contains(Role.Responsible))
        {
            throw new ApiError(403, "forbidden", "Você não tem permissão para isso.");
        }

        return membership;
    }

    public static Task<Consent?> FindConsentAsync(
        ZelarDbContext database, Guid patientId, CancellationToken cancellationToken) =>
        database.Consents.Active().SingleOrDefaultAsync(
            consent => consent.PatientId == patientId, cancellationToken);

    public static async Task<Consent> RequireConsentAsync(
        ZelarDbContext database, Guid patientId, CancellationToken cancellationToken) =>
        await FindConsentAsync(database, patientId, cancellationToken)
        ?? throw new ApiError(
            409, "consent_required", "Sem consentimento ativo, dados de saúde não podem ser alterados.");
}
