using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Zelar.Api.Common;
using Zelar.Api.Data;
using Zelar.Api.Modules.Shifts;
using Zelar.Api.Modules.Team;

namespace Zelar.Api.Modules.Assistant.Tools;

public class ScheduleTool(ZelarDbContext database, TimeProvider clock) : QueryTool(database, clock)
{
    public override string Name => "get_schedule";

    public override string Description =>
        "Escala de um período de até 31 dias: turnos, horários vagos e os membros da equipe.";

    public override IReadOnlyDictionary<string, JsonElement> Parameters { get; } =
        new Dictionary<string, JsonElement> { ["from"] = ToolInput.Date, ["to"] = ToolInput.Date };

    protected override Source Source => new("Escala", "/escala");

    protected override async Task<object> QueryAsync(Query query, CancellationToken cancellationToken)
    {
        var (from, end) = query.Call.Period();
        var roles = await PatientAccess.RolesAsync(Database, query.Call.UserId, query.Patient.Id, cancellationToken);
        return PatientAccess.Allows(roles, Permission.ViewFullSchedule)
            ? await FullAsync(query, from, end, cancellationToken)
            : await OwnAsync(query, roles.Contains(Role.Caregiver), from, end, cancellationToken);
    }

    private async Task<object> FullAsync(
        Query query, DateOnly from, DateOnly end, CancellationToken cancellationToken)
    {
        var schedule = await ScheduleQueries.ScheduleAsync(
            Database, query.Patient.Id, from, end, query.Now, cancellationToken);
        var members = await (
            from membership in Database.Memberships
            where membership.PatientId == query.Patient.Id && membership.RemovedAt == null
            join user in Database.Users on membership.UserId equals user.Id
            orderby membership.JoinedAt, membership.Id
            select new { user.Id, user.Name, membership.Roles })
            .ToListAsync(cancellationToken);
        return new
        {
            shifts = schedule.Shifts.Select(shift => new
            {
                shift.Id,
                shift.Caregiver,
                shift.Start,
                shift.End,
                shift.Status,
                shift.Note,
            }),
            vacant = schedule.Gaps,
            members = members.Select(member => new
            {
                member.Id,
                name = ShiftCaregiver.FirstName(member.Name),
                member.Roles,
            }),
        };
    }

    /// <summary>A "Minha agenda", sem nome de ninguém (contrato 5.5).</summary>
    private async Task<object> OwnAsync(
        Query query, bool isCaregiver, DateOnly from, DateOnly end, CancellationToken cancellationToken)
    {
        var agenda = await ScheduleQueries.PatientAgendaAsync(
            Database, query.Call.UserId, query.Patient, isCaregiver, from, end, query.Now, cancellationToken);
        return new
        {
            myShifts = agenda.Shifts.Select(shift => new
            {
                shift.Id,
                shift.Start,
                shift.End,
                shift.Status,
                shift.Note,
            }),
            vacant = agenda.Open.Select(open => new { open.Start, open.End }),
        };
    }
}
