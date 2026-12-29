using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;
using Zelar.Api.Modules.Shifts;

namespace Zelar.Api.Modules.Team;

/// <summary>O id é o da conta da pessoa.</summary>
public record Member(Guid Id, string Name, string Relation, string Phone, Role[] Roles, bool IsYou);

public record RolesRequest(
    [MinLength(1, ErrorMessage = "Escolha ao menos uma opção.")]
    [MaxLength(3, ErrorMessage = "Escolha até três opções.")]
    Role[] Roles);

/// <summary>Os turnos que ficaram sem ninguém.</summary>
public record RemovalResponse(VacatedShift[] VacatedShifts);

public record InvitationRequest(
    [property: Required(ErrorMessage = "Informe o nome.")]
    [property: StringLength(120, ErrorMessage = "Use até 120 caracteres.")]
    string Name,
    [property: Required(ErrorMessage = "Informe a relação.")]
    [property: StringLength(30, ErrorMessage = "Use até 30 caracteres.")]
    string Relation,
    [property: Required(ErrorMessage = "Informe o celular ou o e-mail.")]
    [property: StringLength(254, ErrorMessage = "Informe um celular ou e-mail válido.")]
    string Contact,
    [property: MinLength(1, ErrorMessage = "Escolha ao menos uma opção.")]
    [property: MaxLength(3, ErrorMessage = "Escolha até três opções.")]
    Role[] Roles,
    Guid? Id = null) : IValidatableObject
{
    public string NormalizedContact => Contact.Contains('@')
        ? Contact.Trim().ToLowerInvariant()
        : new string([.. Contact.Where(char.IsAsciiDigit)]);

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        var valid = Contact.Contains('@')
            ? new EmailAddressAttribute().IsValid(NormalizedContact)
            : NormalizedContact.Length is 10 or 11;
        if (!valid)
        {
            yield return new ValidationResult("Informe um celular ou e-mail válido.", [nameof(Contact)]);
        }
    }
}

/// <summary>O código só existe na resposta de criar e de reenviar: o servidor guarda apenas o hash.</summary>
/// <param name="Status">Na lista, só pendente ou vencido; a criação reenviada pode trazer um já respondido.</param>
/// <param name="Emailed">Se o Zelar mandou o link por e-mail; falso na lista.</param>
public record InvitationResponse(
    Guid Id, string Name, string Relation, Role[] Roles, string Contact, DateTimeOffset SentAt,
    DateTimeOffset ExpiresAt, bool Expired, InvitationStatus Status, string? Code, bool Emailed)
{
    public static InvitationResponse From(
        Invitation invitation, DateTimeOffset now, string? code = null, bool emailed = false) => new(
        invitation.Id, invitation.Name, invitation.Relation, invitation.Roles, invitation.Contact, invitation.SentAt,
        invitation.ExpiresAt, invitation.ExpiresAt <= now, invitation.StatusAt(now), code,
        emailed);
}

public enum InvitationStatus
{
    Pending,
    Used,
    Expired,
    Canceled,
    Declined,
}

/// <summary>Visível sem conta: nada de saúde nem de contato.</summary>
/// <param name="AlreadyMember">Só para quem está logado: se a conta já faz parte do cuidado deste paciente.</param>
public record InvitationPreview(
    string PatientName, string InvitedBy, Role[] Roles, DateTimeOffset ExpiresAt, InvitationStatus Status,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] bool? AlreadyMember);

public record DeclineRequest(
    [StringLength(500, ErrorMessage = "Use até 500 caracteres.")]
    string? Note = null);
