using Zelar.Api.Common;

namespace Zelar.Api.Modules.Shopping;

public enum ShoppingStatus
{
    Open,
    Claimed,
    Done,
    Removed,
}

/// <summary>Um insumo que está faltando na casa do paciente (contrato 4.1). Sem estoque, preço nem compra.</summary>
public class ShoppingItem
{
    /// <summary>Vem do aparelho.</summary>
    public required Guid Id { get; init; }
    public required Guid PatientId { get; init; }
    public required string Title { get; set; }

    /// <summary>O nome sem maiúsculas, acentos nem espaços a mais: é por ele que o repetido não duplica.</summary>
    public required string NormalizedTitle { get; set; }
    public string? Quantity { get; set; }
    public string? Notes { get; set; }
    public bool Urgent { get; set; }

    /// <summary>O remédio do plano, quando veio de "Está acabando".</summary>
    public Guid? MedicationId { get; set; }
    public ShoppingStatus Status { get; set; }
    public Guid? ClaimedByUserId { get; set; }
    public DateTimeOffset? ClaimedAt { get; set; }
    public Guid? DoneByUserId { get; set; }
    public DateTimeOffset? DoneAt { get; set; }
    public required Guid CreatedByUserId { get; init; }
    public required AuditVia CreatedVia { get; init; }

    /// <summary>A hora do lançamento no aparelho; <see cref="ReceivedAt"/> é a do servidor.</summary>
    public required DateTimeOffset CreatedAt { get; init; }
    public required DateTimeOffset ReceivedAt { get; init; }
    public DateTimeOffset? RemovedAt { get; set; }

    /// <summary>
    /// Só na linha de um id repetido, que nasce removida: o que o aparelho fizer sobre ele cai no item que já existia.
    /// </summary>
    public Guid? MergedIntoId { get; set; }
    public uint Version { get; set; }

    public bool IsListed => Status is ShoppingStatus.Open or ShoppingStatus.Claimed;
}
