using System.Security.Claims;
using System.Text.Json.Serialization;
using Microsoft.EntityFrameworkCore;
using Zelar.Api.Common;
using Zelar.Api.Data;
using Zelar.Api.Modules.Auth;
using Zelar.Api.Modules.Team;

namespace Zelar.Api.Modules.Records;

/// <summary>O <c>Note</c> da spec 07.</summary>
public record AccountResponse(
    Guid Id, Guid PatientId, string Text, DateTimeOffset At,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Involved, string Author,
    DateTimeOffset CreatedAt);

/// <summary>Só leitura: relato é gravado pelo assistente.</summary>
public static class AccountEndpoints
{
    public static void MapAccounts(this IEndpointRouteBuilder api) =>
        api.MapGet("/patients/{patientId:guid}/accounts", ListAsync).Requires(Permission.View);

    /// <param name="from">Data local AAAA-MM-DD; <paramref name="to"/> entra no período.</param>
    private static async Task<AccountResponse[]> ListAsync(
        Guid patientId, string? from, string? to, ClaimsPrincipal principal, ZelarDbContext database,
        CancellationToken cancellationToken)
    {
        var userId = principal.UserId();
        var roles = await PatientAccess.RolesAsync(database, userId, patientId, cancellationToken);
        var timeZone = await database.Patients.Where(patient => patient.Id == patientId)
            .Select(patient => patient.TimeZone)
            .SingleAsync(cancellationToken);
        return await AccountRules.ListAsync(
            database, patientId, roles.Contains(Role.Responsible) ? null : userId,
            from is null ? null : StartOf(RecordRules.ParseDate(from), timeZone),
            to is null ? null : StartOf(RecordRules.ParseDate(to).AddDays(1), timeZone),
            cancellationToken);
    }

    private static DateTimeOffset StartOf(DateOnly day, string timeZone) =>
        PatientTime.ToInstant(day, TimeOnly.MinValue, timeZone);
}
