using Microsoft.EntityFrameworkCore;
using Zelar.Api.Data;
using Zelar.Api.Modules.Auth;
using Zelar.Api.Modules.Patients;
using Zelar.Api.Modules.Team;

namespace Zelar.Api.Common;

/// <summary>As linhas da tabela de permissões. Regras finas ("só os seus") ficam no módulo.</summary>
public enum Permission
{
    View,
    Edit,
    ViewFullSchedule,
    ExportShifts,
    RecordCare,
    VolunteerForShift,
    UseAssistant,
    TriggerEmergency,
    GenerateReport,
    ManageData,
}

/// <summary>Único ponto de autorização e de consentimento por paciente.</summary>
public static class PatientAccess
{
    /// <summary>Confere a permissão antes da rota, que precisa ter <c>{patientId}</c>.</summary>
    public static TBuilder Requires<TBuilder>(this TBuilder builder, Permission permission)
        where TBuilder : IEndpointConventionBuilder =>
        builder.AddEndpointFilter(async (context, next) =>
        {
            var http = context.HttpContext;
            await RequireAsync(
                http.RequestServices.GetRequiredService<ZelarDbContext>(), http.User.UserId(),
                Guid.Parse((string)http.Request.RouteValues["patientId"]!), permission, http.RequestAborted);
            return await next(context);
        });

    /// <summary>
    /// Para escrever: trava o paciente e confere a permissão de novo, porque o vínculo pode ter mudado enquanto
    /// se esperava a trava.
    /// </summary>
    public static async Task<Patient> LockAsync(
        ZelarDbContext database, Guid userId, Guid patientId, Permission permission,
        CancellationToken cancellationToken)
    {
        var patient = await PatientEndpoints.LockPatientAsync(database, patientId, cancellationToken);
        await RequireAsync(database, userId, patientId, permission, cancellationToken);
        return patient;
    }

    /// <summary>
    /// A trava para lançar um registro ou um turno, que todos os papéis podem. Para a fila do aparelho vale quem
    /// era membro em <paramref name="queuedAt"/> (contrato 10.7).
    /// </summary>
    public static async Task<(Patient Patient, Role[] Roles, DateTimeOffset? RemovedAt)> LockToRecordAsync(
        ZelarDbContext database, Guid userId, Guid patientId, DateTimeOffset? queuedAt,
        CancellationToken cancellationToken)
    {
        var patient = await PatientEndpoints.LockPatientAsync(database, patientId, cancellationToken);
        if (queuedAt is null)
        {
            return (patient, await RolesAsync(database, userId, patientId, cancellationToken), null);
        }

        var membership = await MembershipAsync(database, userId, patientId, cancellationToken);
        return membership.RemovedAt <= queuedAt
            ? throw new ApiError(403, "forbidden", "Seu acesso foi removido antes deste lançamento.")
            : (patient, [.. membership.Roles], membership.RemovedAt);
    }

    /// <summary>Quem nunca foi membro recebe 404.</summary>
    public static async Task<bool> WasRemovedAsync(
        ZelarDbContext database, Guid userId, Guid patientId, CancellationToken cancellationToken) =>
        (await MembershipAsync(database, userId, patientId, cancellationToken)).RemovedAt is not null;

    /// <summary>Sem vínculo ativo responde 404, para não revelar que o paciente existe.</summary>
    public static async Task RequireAsync(
        ZelarDbContext database, Guid userId, Guid patientId, Permission permission,
        CancellationToken cancellationToken)
    {
        var roles = await RolesAsync(database, userId, patientId, cancellationToken);
        if (!Allows(roles, permission))
        {
            throw new ApiError(403, "forbidden", "Você não tem permissão para isso.");
        }
    }

    public static bool Allows(Role[] roles, Permission permission) =>
        roles.Any(RolesAllowedTo(permission).Contains);

    /// <summary>Os papéis de quem tem vínculo ativo, para as regras finas dos módulos.</summary>
    public static async Task<Role[]> RolesAsync(
        ZelarDbContext database, Guid userId, Guid patientId, CancellationToken cancellationToken)
    {
        var membership = await MembershipAsync(database, userId, patientId, cancellationToken);
        return membership.RemovedAt is null ? [.. membership.Roles] : throw ApiError.NotFound();
    }

    public static Task<Consent?> FindConsentAsync(
        ZelarDbContext database, Guid patientId, CancellationToken cancellationToken) =>
        database.Consents.Active().SingleOrDefaultAsync(
            consent => consent.PatientId == patientId, cancellationToken);

    /// <param name="message">Para a ação que não é uma alteração.</param>
    public static async Task<Consent> RequireConsentAsync(
        ZelarDbContext database, Guid patientId, CancellationToken cancellationToken,
        string message = "Sem consentimento ativo, dados de saúde não podem ser alterados.") =>
        await FindConsentAsync(database, patientId, cancellationToken)
        ?? throw new ApiError(409, "consent_required", message);

    public static async Task RequireAiConsentAsync(
        ZelarDbContext database, Guid patientId, CancellationToken cancellationToken)
    {
        if (!(await RequireConsentAsync(database, patientId, cancellationToken)).AiProcessing)
        {
            throw new ApiError(409, "ai_consent_required", "Falta o consentimento para o uso de IA.");
        }
    }

    public static async Task RequirePhotosConsentAsync(
        ZelarDbContext database, Guid patientId, CancellationToken cancellationToken)
    {
        if (!(await RequireConsentAsync(database, patientId, cancellationToken)).Photos)
        {
            throw new ApiError(409, "photos_consent_required", "Falta o consentimento para guardar fotos.");
        }
    }

    private static async Task<Membership> MembershipAsync(
        ZelarDbContext database, Guid userId, Guid patientId, CancellationToken cancellationToken) =>
        await database.Memberships.AsNoTracking().SingleOrDefaultAsync(
            entity => entity.UserId == userId && entity.PatientId == patientId, cancellationToken)
        ?? throw ApiError.NotFound();

    private static Role[] RolesAllowedTo(Permission permission) => permission switch
    {
        Permission.View or Permission.RecordCare or Permission.UseAssistant or Permission.TriggerEmergency =>
            [Role.Responsible, Role.Caregiver, Role.Family],
        Permission.ViewFullSchedule or Permission.GenerateReport => [Role.Responsible, Role.Family],
        Permission.VolunteerForShift => [Role.Caregiver],
        Permission.Edit or Permission.ExportShifts or Permission.ManageData => [Role.Responsible],
        _ => throw new ArgumentOutOfRangeException(nameof(permission)),
    };
}
