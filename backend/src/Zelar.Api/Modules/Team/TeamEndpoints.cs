using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using Zelar.Api.Common;
using Zelar.Api.Data;
using Zelar.Api.Modules.Auth;

namespace Zelar.Api.Modules.Team;

public static class TeamEndpoints
{
    public static void MapTeam(this IEndpointRouteBuilder api) =>
        api.MapGet("/patients/{patientId:guid}/members", ListMembersAsync).Requires(Permission.View);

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
}
