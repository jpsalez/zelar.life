using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using Zelar.Api.Common;
using Zelar.Api.Data;
using Zelar.Api.Modules.Auth;

namespace Zelar.Api.Modules.Team;

public static class TeamEndpoints
{
    public static void MapTeam(this IEndpointRouteBuilder api)
    {
        var patient = api.MapGroup("/patients/{patientId:guid}");
        patient.MapGet("/members", ListMembersAsync).Requires(Permission.View);
        patient.MapPut("/members/{userId:guid}/roles", ChangeRolesAsync).Requires(Permission.Edit);
        patient.MapDelete("/members/{userId:guid}", RemoveAsync).Requires(Permission.Edit);
        patient.MapPost("/leave", LeaveAsync).Requires(Permission.View);
    }

    private static async Task<Member[]> ListMembersAsync(
        Guid patientId, ClaimsPrincipal principal, ZelarDbContext database, CancellationToken cancellationToken)
    {
        var userId = principal.UserId();
        return await (
            from membership in database.Memberships
            where membership.PatientId == patientId && membership.RemovedAt == null
            join user in database.Users on membership.UserId equals user.Id
            orderby membership.JoinedAt, membership.Id
            select new Member(
                user.Id, user.Name, membership.Relation, user.Phone, membership.Roles, user.Id == userId))
            .ToArrayAsync(cancellationToken);
    }

    private static async Task<IResult> ChangeRolesAsync(
        Guid patientId, Guid userId, RolesRequest request, ClaimsPrincipal principal, ZelarDbContext database,
        TimeProvider clock, CancellationToken cancellationToken)
    {
        await MemberWriter.ChangeRolesAsync(
            database, principal.UserId(), patientId, userId, request.Roles, clock, cancellationToken);
        return Results.NoContent();
    }

    private static async Task<RemovalResponse> RemoveAsync(
        Guid patientId, Guid userId, ClaimsPrincipal principal, ZelarDbContext database, TimeProvider clock,
        CancellationToken cancellationToken) =>
        new(await MemberWriter.RemoveAsync(
            database, principal.UserId(), patientId, userId, clock, cancellationToken));

    private static async Task<IResult> LeaveAsync(
        Guid patientId, ClaimsPrincipal principal, ZelarDbContext database, TimeProvider clock,
        CancellationToken cancellationToken)
    {
        await MemberWriter.LeaveAsync(database, principal.UserId(), patientId, clock, cancellationToken);
        return Results.NoContent();
    }
}
