namespace Zelar.Api.Modules.Team;

public class Invitation
{
    public Guid Id { get; init; } = Guid.CreateVersion7();
    public required Guid PatientId { get; init; }
    public required string Name { get; init; }
    public required string Relation { get; init; }
    public required Role[] Roles { get; init; }
    public required string Contact { get; init; }
    public string CodeHash { get; set; } = "";

    /// <summary>Quem criou ou reenviou por último, e portanto tem o código atual.</summary>
    public required Guid CreatedByUserId { get; set; }

    public DateTimeOffset SentAt { get; set; }
    public DateTimeOffset ExpiresAt { get; set; }
    public DateTimeOffset? AcceptedAt { get; set; }
    public Guid? AcceptedByUserId { get; set; }
    public DateTimeOffset? CanceledAt { get; set; }
    public DateTimeOffset? DeclinedAt { get; set; }
    public string? DeclineNote { get; set; }

    /// <summary>Sem aceite, recusa nem cancelamento; pode estar vencido.</summary>
    public bool IsUnanswered => AcceptedAt is null && CanceledAt is null && DeclinedAt is null;

    public InvitationStatus StatusAt(DateTimeOffset now) => this switch
    {
        { AcceptedAt: not null } => InvitationStatus.Used,
        { CanceledAt: not null } => InvitationStatus.Canceled,
        { DeclinedAt: not null } => InvitationStatus.Declined,
        _ when ExpiresAt <= now => InvitationStatus.Expired,
        _ => InvitationStatus.Pending,
    };
}

public static class InvitationQueries
{
    /// <summary><see cref="Invitation.IsUnanswered"/>, em consulta.</summary>
    public static IQueryable<Invitation> Pending(this IQueryable<Invitation> invitations) =>
        invitations.Where(invitation =>
            invitation.AcceptedAt == null && invitation.CanceledAt == null && invitation.DeclinedAt == null);
}
