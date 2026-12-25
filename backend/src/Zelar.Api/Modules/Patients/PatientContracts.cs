using System.ComponentModel.DataAnnotations;
using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;
using Zelar.Api.Common;
using Zelar.Api.Modules.Assistant;
using Zelar.Api.Modules.Emergency;
using Zelar.Api.Modules.Handoff;
using Zelar.Api.Modules.Inbox;
using Zelar.Api.Modules.Plan;
using Zelar.Api.Modules.Records;
using Zelar.Api.Modules.Reports;
using Zelar.Api.Modules.Shifts;
using Zelar.Api.Modules.Shopping;
using Zelar.Api.Modules.Team;

namespace Zelar.Api.Modules.Patients;

/// <summary>Lista sem itens nulos e, se for de texto, com itens de tamanho limitado.</summary>
public class ItemsAttribute(int maxLength = int.MaxValue) : ValidationAttribute
{
    public override bool IsValid(object? value) => value is null
        || ((IEnumerable<object?>)value).All(
            item => item is not null && (item is not string text || text.Length <= maxLength));
}

public record AddressData(
    [StringLength(200, ErrorMessage = "Use até 200 caracteres.")]
    string Street,
    [StringLength(100, ErrorMessage = "Use até 100 caracteres.")]
    string Complement,
    [StringLength(100, ErrorMessage = "Use até 100 caracteres.")]
    string City);

public record HealthPlanData(
    [StringLength(100, ErrorMessage = "Use até 100 caracteres.")]
    string Name,
    [StringLength(100, ErrorMessage = "Use até 100 caracteres.")]
    string Number);

public record CoverageData(
    int[] Days,
    [Required(ErrorMessage = "Informe o início.")]
    [RegularExpression(TimeText.Pattern, ErrorMessage = TimeText.Message)]
    string From,
    [Required(ErrorMessage = "Informe o fim.")]
    [RegularExpression(TimeText.Pattern, ErrorMessage = TimeText.Message)]
    string To);

/// <summary>Campo ausente não muda; horário vazio apaga.</summary>
public record RoutineChanges(
    [RegularExpression(TimeText.Pattern, ErrorMessage = TimeText.Message)]
    string? WakeUp = null,
    [RegularExpression(TimeText.Pattern, ErrorMessage = TimeText.Message)]
    string? Bedtime = null);

public record RoutineData(string WakeUp, string Meals, string Bedtime);

public static class TimeText
{
    public const string Pattern = "^([01][0-9]|2[0-3]):[0-5][0-9]$";
    public const string Message = "Informe o horário como 07:00.";

    public static TimeOnly? Parse(string value) =>
        value.Length == 0 ? null : TimeOnly.ParseExact(value, "HH:mm", CultureInfo.InvariantCulture);

    public static string Format(TimeOnly? time) => time?.ToString("HH:mm", CultureInfo.InvariantCulture) ?? "";
}

public record ConsentInput(
    GivenAs GivenAs,
    [Required(ErrorMessage = "Informe quem está consentindo.")]
    [StringLength(120, ErrorMessage = "Use até 120 caracteres.")]
    string GivenByName,
    [AllowedValues(true, ErrorMessage = "Sem o consentimento dos dados de saúde não há cadastro.")]
    bool HealthData,
    bool AiProcessing,
    bool Photos,
    bool DeclaredLegitimacy = false) : IValidatableObject
{
    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (GivenAs != GivenAs.Patient && !DeclaredLegitimacy)
        {
            yield return new ValidationResult(
                "Declare que tem legitimidade para consentir.", [nameof(DeclaredLegitimacy)]);
        }
    }
}

public record ConsentChoices(bool AiProcessing, bool Photos);

public record NewPatientRequest(
    [StringLength(120, ErrorMessage = "Use até 120 caracteres.")]
    string FullName,
    [StringLength(60, ErrorMessage = "Use até 60 caracteres.")]
    string Nickname,
    DateOnly BirthDate,
    AddressData Address,
    ConsentInput Consent,
    bool NoCoverage = false,
    Guid? Id = null);

public record ProfileChanges
{
    public required uint Version { get; init; }
    [StringLength(120, ErrorMessage = "Use até 120 caracteres.")]
    public string? FullName { get; init; }
    [StringLength(60, ErrorMessage = "Use até 60 caracteres.")]
    public string? Nickname { get; init; }
    public DateOnly? BirthDate { get; init; }
    public AddressData? Address { get; init; }

    /// <summary>Nulo apaga o plano de saúde; por isso é preciso saber se o campo veio.</summary>
    public HealthPlanData? HealthPlan
    {
        get;
        init
        {
            field = value;
            ChangesHealthPlan = true;
        }
    }

    [JsonIgnore]
    public bool ChangesHealthPlan { get; private init; }

    [MaxLength(50, ErrorMessage = "Use até 50 itens.")]
    [Items(100, ErrorMessage = "Use até 100 caracteres em cada item.")]
    public string[]? Conditions { get; init; }
    [MaxLength(50, ErrorMessage = "Use até 50 itens.")]
    [Items(100, ErrorMessage = "Use até 100 caracteres em cada item.")]
    public string[]? Allergies { get; init; }
    [StringLength(500, ErrorMessage = "Use até 500 caracteres.")]
    public string? Mobility { get; init; }
    [StringLength(2000, ErrorMessage = "Use até 2000 caracteres.")]
    public string? Personality { get; init; }
    [MaxLength(21, ErrorMessage = "Use até 21 janelas.")]
    [Items(ErrorMessage = "Há uma janela vazia.")]
    public CoverageData[]? Coverage { get; init; }
    public bool? NoCoverage { get; init; }
    public RoutineChanges? Routine { get; init; }

    /// <summary>Sem consentimento só o endereço muda, porque é usado na emergência.</summary>
    [JsonIgnore]
    public bool ChangesMoreThanAddress =>
        FullName is not null || Nickname is not null || BirthDate is not null || ChangesHealthPlan
        || Conditions is not null || Allergies is not null || Mobility is not null || Personality is not null
        || Coverage is not null || NoCoverage is not null || Routine is not null;
}

public record ProfileResponse(
    string FullName, string Nickname, DateOnly BirthDate, AddressData Address, HealthPlanData? HealthPlan,
    string[] Conditions, string[] Allergies, string Mobility, string Personality, CoverageData[] Coverage,
    bool NoCoverage, RoutineData Routine, string TimeZone, uint Version)
{
    public static ProfileResponse From(Patient patient, IEnumerable<CoverageWindow> coverage, string meals) => new(
        patient.FullName, patient.Nickname, patient.BirthDate,
        new(patient.Street, patient.Complement, patient.City),
        patient.HealthPlanName is null ? null : new(patient.HealthPlanName, patient.HealthPlanNumber ?? ""),
        patient.Conditions, patient.Allergies, patient.Mobility, patient.Personality,
        [.. coverage.Select(window => new CoverageData(
            window.Days, TimeText.Format(window.From), TimeText.Format(window.To)))],
        patient.NoCoverage, new(TimeText.Format(patient.WakeUp), meals, TimeText.Format(patient.Bedtime)),
        patient.TimeZone, patient.Version);
}

/// <param name="HadShift">Quem consulta já fez um turno com o paciente: lê as próprias passagens.</param>
public record PatientListItem(
    Guid Id, string Name, DateOnly BirthDate, Role[] Roles, bool HasAllergy, bool AssistantOff, bool ConsentRevoked,
    DateTimeOffset? DeleteAt, string TimeZone, bool HadShift)
{
    public static PatientListItem From(Patient patient, Membership membership, Consent? consent, bool hadShift) =>
        new(
            patient.Id, patient.Nickname, patient.BirthDate, membership.Roles, patient.Allergies.Length > 0,
            consent is not { AiProcessing: true }, consent is null, patient.DeleteAt, patient.TimeZone, hadShift);
}

public record ConsentResponse(
    GivenAs GivenAs, string GivenByName, string OnBehalfOf, DateTimeOffset GivenAt, string Version, bool HealthData,
    bool AiProcessing, bool Photos)
{
    public static ConsentResponse From(Consent consent) => new(
        consent.GivenAs, consent.GivenByName, consent.OnBehalfOf, consent.GivenAt, consent.Version,
        consent.HealthData, consent.AiProcessing, consent.Photos);
}

public record AuditItem(
    Guid Id, Guid? ActorUserId, string? ActorName, AuditVia Via, string Action, string EntityType, Guid EntityId,
    JsonElement? Before, JsonElement? After, DateTimeOffset At);

public record AuditPage(AuditItem[] Items, Guid? NextCursor);

public record DeletionRequest(string Confirmation);

public record DeletionResponse(DateTimeOffset DeleteAt);

/// <summary>Cada módulo acrescenta a sua seção. Nada de códigos de convite, senhas ou hashes.</summary>
public record PatientExport(
    DateTimeOffset ExportedAt, ProfileResponse Profile, ExportedConsent[] Consents, ExportedMember[] Members,
    ExportedInvitation[] Invitations, PlanExport Plan, ExportedCareRecord[] Records, ExportedPhoto[] Photos,
    ShiftResponse[] Shifts, ExportedShiftSeries[] ShiftSeries, ShiftRequestResponse[] ShiftRequests,
    ExportedHandoff[] Handoffs, ExportedPlanChangeSeen[] PlanChangesSeen, QuestionResponse[] Questions,
    CareSignal[] CareSignals, ExportedInboxItem[] Notices, ExportedEmergency[] Emergencies,
    Message[] Conversation, ExportedProposal[] Proposals, string Memory, AccountResponse[] Accounts,
    ExportedReport[] Reports, SupplyResponse[] Supplies, AgentActionResponse[] AssistantActions,
    AuditItem[] Audit);

public record ExportedConsent(
    GivenAs GivenAs, string GivenByName, string OnBehalfOf, DateTimeOffset GivenAt, string Version, bool HealthData,
    bool AiProcessing, bool Photos, DateTimeOffset? RevokedAt, DateTimeOffset? SupersededAt)
{
    public static ExportedConsent From(Consent consent) => new(
        consent.GivenAs, consent.GivenByName, consent.OnBehalfOf, consent.GivenAt, consent.Version,
        consent.HealthData, consent.AiProcessing, consent.Photos, consent.RevokedAt, consent.SupersededAt);
}

public record ExportedMember(
    string Name, string Relation, string? Phone, Role[] Roles, DateTimeOffset JoinedAt, DateTimeOffset? RemovedAt);

public record ExportedInvitation(
    string Name, string Relation, Role[] Roles, string? Contact, DateTimeOffset SentAt, DateTimeOffset ExpiresAt,
    DateTimeOffset? AcceptedAt, DateTimeOffset? CanceledAt, DateTimeOffset? DeclinedAt, string? DeclineNote)
{
    public static ExportedInvitation From(Invitation invitation, bool hideContact) => new(
        invitation.Name, invitation.Relation, invitation.Roles, hideContact ? null : invitation.Contact, invitation.SentAt,
        invitation.ExpiresAt, invitation.AcceptedAt, invitation.CanceledAt, invitation.DeclinedAt,
        invitation.DeclineNote);
}
