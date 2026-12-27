using System.ComponentModel.DataAnnotations;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;

namespace Zelar.Api.Modules.Plan;

public record NewPlanItem<TData>(
    TData Input, DateTimeOffset? EffectiveFrom = null, bool ConfirmAllergy = false, Guid? Id = null)
    where TData : PlanData;

public record PlanItemChange<TData>(
    TData Input, uint Version, DateTimeOffset? EffectiveFrom = null, bool ConfirmAllergy = false)
    where TData : PlanData;

public record SuspendRequest(
    [Required(ErrorMessage = "Informe o motivo.")]
    [StringLength(500, ErrorMessage = "Use até 500 caracteres.")]
    string Reason,
    uint Version,
    DateTimeOffset? EffectiveFrom = null);

public record ReactivateRequest(uint Version, DateTimeOffset? EffectiveFrom = null);

/// <summary>Cada item traz os campos do tipo, mais situação, vigência, versão e a próxima mudança.</summary>
public record CarePlan(
    int PlanVersion, JsonObject[] Medications, JsonObject[] Routines, CareNoteResponse[] Notes,
    ContactResponse[] Contacts);

public record HistoryEntry(
    Guid Id, DateTimeOffset At, DateTimeOffset EffectiveFrom, string By, string What,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Before,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? After,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Reason);

public record CareNoteData(
    CareNoteKind Kind,
    [Required(ErrorMessage = "Escreva o título.")]
    [StringLength(120, ErrorMessage = "Use até 120 caracteres.")]
    string Title,
    [Required(ErrorMessage = "Escreva o que fazer ou evitar.")]
    [StringLength(2000, ErrorMessage = "Use até 2000 caracteres.")]
    string Text,
    Guid? Id = null);

public record CareNoteChange(
    CareNoteKind Kind,
    [Required(ErrorMessage = "Escreva o título.")]
    [StringLength(120, ErrorMessage = "Use até 120 caracteres.")]
    string Title,
    [Required(ErrorMessage = "Escreva o que fazer ou evitar.")]
    [StringLength(2000, ErrorMessage = "Use até 2000 caracteres.")]
    string Text,
    uint Version);

public record CareNoteResponse(Guid Id, CareNoteKind Kind, string Title, string Text, uint Version)
{
    public static CareNoteResponse From(CareNote note) =>
        new(note.Id, note.Kind, note.Title, note.Text, note.Version);
}

public record ContactData(
    ContactKind Kind,
    [Required(ErrorMessage = "Escreva o nome.")]
    [StringLength(120, ErrorMessage = "Use até 120 caracteres.")]
    string Name,
    [Required(ErrorMessage = "Informe o telefone.")]
    [StringLength(30, ErrorMessage = "Use até 30 caracteres.")]
    string Phone,
    [StringLength(200, ErrorMessage = "Use até 200 caracteres.")]
    string? Note = null,
    Guid? Id = null);

public record ContactChange(
    ContactKind Kind,
    [Required(ErrorMessage = "Escreva o nome.")]
    [StringLength(120, ErrorMessage = "Use até 120 caracteres.")]
    string Name,
    [Required(ErrorMessage = "Informe o telefone.")]
    [StringLength(30, ErrorMessage = "Use até 30 caracteres.")]
    string Phone,
    uint Version,
    [StringLength(200, ErrorMessage = "Use até 200 caracteres.")]
    string? Note = null);

public record ContactResponse(
    Guid Id, ContactKind Kind, string Name, string Phone,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Note,
    uint Version)
{
    public static ContactResponse From(Contact contact) =>
        new(contact.Id, contact.Kind, contact.Name, contact.Phone, contact.Note, contact.Version);
}

public record PlanExport(
    int PlanVersion, ExportedPlanItem[] Items, CareNoteResponse[] Notes, ContactResponse[] Contacts);

public record ExportedPlanItem(
    Guid Id, PlanItemKind Kind, DateTimeOffset CreatedAt, DateTimeOffset? DeletedAt, ExportedPlanVersion[] Versions);

public record ExportedPlanVersion(
    int PlanVersion, PlanAction Action, PlanItemStatus Status, string? SuspendedReason, DateTimeOffset EffectiveFrom,
    DateOnly? AnchorDate, DateTimeOffset CreatedAt, DateTimeOffset? SupersededAt, string? By, JsonNode Data);
