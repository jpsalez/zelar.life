namespace Zelar.Api.Modules.Team;

public enum Role
{
    Responsible,
    Caregiver,
    Family,
}

public class Membership
{
    public Guid Id { get; init; } = Guid.CreateVersion7();
    public required Guid UserId { get; init; }
    public required Guid PatientId { get; init; }
    public required Role[] Roles { get; set; }
    public required string Relation { get; set; }
    public required DateTimeOffset JoinedAt { get; init; }
    public DateTimeOffset? RemovedAt { get; set; }

    /// <summary>Não é apagada na volta: convites enviados até ela não valem mais para esta conta.</summary>
    public DateTimeOffset? LastRemovedAt { get; set; }

    /// <summary>Todo familiar e todo responsável também cuidam.</summary>
    public static Role[] Complete(IEnumerable<Role> roles)
    {
        var complete = roles.ToHashSet();
        if (complete.Contains(Role.Family) || complete.Contains(Role.Responsible))
        {
            complete.Add(Role.Caregiver);
        }

        return [.. complete.Order()];
    }

    /// <summary>Quem não é da família cuida por profissão.</summary>
    public static bool IsProfessional(IEnumerable<Role> roles) => !roles.Contains(Role.Family);
}
