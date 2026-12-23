namespace Zelar.Api.Modules.Team;

/// <summary>O id é o da conta da pessoa.</summary>
public record Member(Guid Id, string Name, string Relation, string Phone, Role[] Roles, bool IsYou);
