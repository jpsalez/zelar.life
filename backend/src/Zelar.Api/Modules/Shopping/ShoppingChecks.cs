using Microsoft.EntityFrameworkCore;
using Zelar.Api.Common;
using Zelar.Api.Data;
using Zelar.Api.Modules.Plan;
using Zelar.Api.Modules.Records;
using Zelar.Api.Modules.Team;

namespace Zelar.Api.Modules.Shopping;

/// <summary>O que a Reposição confere antes de mudar um item.</summary>
public static class ShoppingChecks
{
    public const int MaxTitleLength = 80;
    public const int MaxQuantityLength = 40;
    public const int MaxNotesLength = 500;

    /// <summary>"Está acabando" só vale para remédio do plano deste paciente.</summary>
    public static async Task CheckMedicationAsync(
        ZelarDbContext database, Guid patientId, Guid? medicationId, CancellationToken cancellationToken)
    {
        if (medicationId is not null && !await database.PlanItems.AnyAsync(
            item => item.Id == medicationId && item.PatientId == patientId
                && item.Kind == PlanItemKind.Medication && item.DeletedAt == null,
            cancellationToken))
        {
            throw RecordRules.Invalid("Este remédio não está no plano.");
        }
    }

    public static (string Title, string Normalized, string? Quantity, string? Notes) Fields(
        string? title, string? quantity, string? notes)
    {
        var name = title?.Trim();
        if (string.IsNullOrEmpty(name))
        {
            throw RecordRules.Invalid("Diga o que está faltando.");
        }

        var (amount, remark) = (Filled(quantity), Filled(notes));
        RecordRules.CheckLength(name, MaxTitleLength);
        RecordRules.CheckLength(amount, MaxQuantityLength);
        RecordRules.CheckLength(remark, MaxNotesLength);
        // Um nome só de símbolos não tem palavras: vale como foi escrito.
        var words = TextWords.Of(name);
        return (name, words.Length > 0 ? words : name.ToLowerInvariant(), amount, remark);
    }

    private static string? Filled(string? text) => string.IsNullOrWhiteSpace(text) ? null : text.Trim();

    /// <summary>O item como o rascunho o pede, ainda fora da lista.</summary>
    public static ShoppingItem Build(
        Guid userId, Guid patientId, SupplyDraft draft, AuditVia via, DateTimeOffset now)
    {
        if (draft.Id == Guid.Empty)
        {
            throw RecordRules.Invalid();
        }

        var (title, normalized, quantity, notes) = Fields(draft.Title, draft.Quantity, draft.Notes);
        return new()
        {
            Id = draft.Id,
            PatientId = patientId,
            Title = title,
            NormalizedTitle = normalized,
            Quantity = quantity,
            Notes = notes,
            Urgent = draft.Urgent,
            MedicationId = draft.MedicationId,
            Status = ShoppingStatus.Open,
            CreatedByUserId = userId,
            CreatedVia = via,
            CreatedAt = LaunchedAt(draft.CreatedAt, now),
            ReceivedAt = now,
        };
    }

    public static void RequireOwner(ShoppingItem item, Guid userId, Role[] roles)
    {
        if (item.CreatedByUserId != userId && !roles.Contains(Role.Responsible))
        {
            throw new ApiError(403, "forbidden", "Só quem pediu o item ou quem organiza o cuidado pode mudá-lo.");
        }
    }

    public static void RequireListed(ShoppingItem item)
    {
        if (!item.IsListed)
        {
            throw new ApiError(
                409, "item_closed",
                item.Status == ShoppingStatus.Done ? "Este item já chegou." : "Este item foi removido da lista.");
        }
    }

    /// <param name="window">Nulo quando quem chama já conferiu o prazo dele.</param>
    public static void CheckWindow(DateTimeOffset at, DateTimeOffset now, TimeSpan? window)
    {
        if (window is { } limit && now - at > limit)
        {
            throw new ApiError(409, "undo_expired", "O prazo para desfazer acabou.");
        }
    }

    /// <summary>A hora do aparelho, sem passar da do servidor.</summary>
    public static DateTimeOffset LaunchedAt(DateTimeOffset? deviceTime, DateTimeOffset now)
    {
        var at = deviceTime?.ToUniversalTime() ?? now;
        if (!RecordRules.IsSupported(at.Year))
        {
            throw RecordRules.Invalid("Confira a data.");
        }

        return at > now ? now : at;
    }
}
