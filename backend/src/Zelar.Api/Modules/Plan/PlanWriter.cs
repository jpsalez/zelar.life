using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using Zelar.Api.Common;
using Zelar.Api.Data;
using Zelar.Api.Modules.Inbox;
using Zelar.Api.Modules.Patients;

namespace Zelar.Api.Modules.Plan;

/// <summary>
/// As mudanças do plano, das telas e do assistente. Tudo trava o paciente; os dados chegam normalizados e validados.
/// </summary>
public static class PlanWriter
{
    private static readonly TimeSpan PastTolerance = TimeSpan.FromMinutes(5);
    private static readonly TimeSpan DeleteWindow = TimeSpan.FromHours(24);

    /// <param name="id">
    /// O do aparelho; repetido por quem o criou, devolve o item que já existe. O excluído não vale: devolvê-lo
    /// faria o formulário fechar como se tivesse criado.
    /// </param>
    public static async Task<PlanItem> CreateAsync(
        ZelarDbContext database, Guid userId, Guid patientId, PlanItemKind kind, PlanData data,
        DateTimeOffset? requested, bool confirmAllergy, DateTimeOffset now, CancellationToken cancellationToken,
        Guid? id = null)
    {
        var effectiveFrom = EffectiveFrom(requested, now);
        await using var transaction = await database.BeginOrJoinAsync(cancellationToken);
        var patient = await LockForChangeAsync(database, userId, patientId, cancellationToken);
        if (await database.WasCreatedAsync(patientId, userId, nameof(PlanItem), id, cancellationToken))
        {
            return await database.PlanItems.Include(item => item.Versions).SingleOrDefaultAsync(
                item => item.Id == id && item.PatientId == patientId && item.Kind == kind && item.DeletedAt == null,
                cancellationToken)
                ?? throw ClientIds.InUse();
        }

        if (!confirmAllergy)
        {
            CheckAllergy(data, patient);
        }

        var item = new PlanItem
        {
            Id = ClientIds.OrNew(id),
            PatientId = patientId,
            Kind = kind,
            CreatedAt = now,
            CreatedByUserId = userId,
        };
        database.Add(item);
        await SaveVersionAsync(
            database, patient, item, null, PlanAction.Created, PlanItemStatus.Active, null, Serialize(data),
            effectiveFrom, userId, now, cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return item;
    }

    public static async Task<PlanItem> UpdateAsync(
        ZelarDbContext database, Guid userId, Guid patientId, PlanItemKind kind, Guid itemId, uint version,
        PlanData data, DateTimeOffset? requested, bool confirmAllergy, DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        var effectiveFrom = EffectiveFrom(requested, now);
        await using var transaction = await database.BeginOrJoinAsync(cancellationToken);
        var patient = await LockForChangeAsync(database, userId, patientId, cancellationToken);
        var item = await FindAsync(database, patientId, kind, itemId, version, now, cancellationToken);
        var previous = PlanRules.InForceOrFirst(item.Versions, effectiveFrom);
        var json = Serialize(data);
        // Salvar sem mudar nada não pode virar linha no Histórico nem aviso de mudança.
        if (JsonNode.DeepEquals(JsonNode.Parse(json), JsonNode.Parse(previous.Data))
            && !Superseded(item, effectiveFrom, now).Any())
        {
            return item;
        }

        if (!confirmAllergy && data.Name != PlanQueries.Read(kind, previous.Data).Name)
        {
            CheckAllergy(data, patient);
        }

        await SaveVersionAsync(
            database, patient, item, previous, PlanAction.Changed, previous.Status, previous.SuspendedReason, json,
            effectiveFrom, userId, now, cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return item;
    }

    /// <summary>Com motivo, suspende; sem motivo, reativa.</summary>
    public static async Task<PlanItem> ChangeStatusAsync(
        ZelarDbContext database, Guid userId, Guid patientId, PlanItemKind kind, Guid itemId, uint version,
        DateTimeOffset? requested, string? reason, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var effectiveFrom = EffectiveFrom(requested, now);
        await using var transaction = await database.BeginOrJoinAsync(cancellationToken);
        var patient = await LockForChangeAsync(database, userId, patientId, cancellationToken);
        var item = await FindAsync(database, patientId, kind, itemId, version, now, cancellationToken);
        var previous = PlanRules.InForceOrFirst(item.Versions, effectiveFrom);
        var (action, status) = reason is null
            ? (PlanAction.Reactivated, PlanItemStatus.Active)
            : (PlanAction.Suspended, PlanItemStatus.Suspended);
        // Repetir a situação atual só vale para cancelar uma mudança de situação agendada.
        if (previous.Status == status
            && Superseded(item, effectiveFrom, now).All(scheduled => scheduled.Status == status))
        {
            throw reason is null
                ? new ApiError(409, "not_suspended", "Este item não está suspenso.")
                : new ApiError(409, "already_suspended", "Este item já está suspenso.");
        }

        await SaveVersionAsync(
            database, patient, item, previous, action, status, reason, previous.Data, effectiveFrom, userId, now,
            cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return item;
    }

    public static async Task DeleteAsync(
        ZelarDbContext database, Guid userId, Guid patientId, PlanItemKind kind, Guid itemId, uint version,
        DateTimeOffset now, CancellationToken cancellationToken)
    {
        await using var transaction = await database.BeginOrJoinAsync(cancellationToken);
        var patient = await LockForChangeAsync(database, userId, patientId, cancellationToken);
        var item = await FindAsync(database, patientId, kind, itemId, version, now, cancellationToken);
        if (now - item.CreatedAt >= DeleteWindow)
        {
            throw new ApiError(409, "delete_window_expired", "Depois de 24 horas só é possível suspender.");
        }

        var previous = PlanRules.InForceOrFirst(item.Versions, now);
        item.DeletedAt = now;
        await SaveVersionAsync(
            database, patient, item, previous, PlanAction.Deleted, previous.Status, previous.SuspendedReason,
            previous.Data, now, userId, now, cancellationToken);
        await transaction.CommitAsync(cancellationToken);
    }

    /// <summary>Ausente vale agora; o atraso tolerado do relógio de quem pede também.</summary>
    private static DateTimeOffset EffectiveFrom(DateTimeOffset? requested, DateTimeOffset now)
    {
        if (requested < now - PastTolerance)
        {
            throw new ApiError(400, "validation", "A mudança não pode valer a partir de um momento que já passou.");
        }

        // Uma vigência no passado ficaria atrás de uma mudança feita há pouco e não valeria.
        return requested > now ? requested.Value.ToUniversalTime() : now;
    }

    private static async Task<Patient> LockForChangeAsync(
        ZelarDbContext database, Guid userId, Guid patientId, CancellationToken cancellationToken)
    {
        var patient = await PatientAccess.LockAsync(database, userId, patientId, Permission.Edit, cancellationToken);
        await PatientAccess.RequireConsentAsync(database, patientId, cancellationToken);
        return patient;
    }

    private static async Task<PlanItem> FindAsync(
        ZelarDbContext database, Guid patientId, PlanItemKind kind, Guid itemId, uint version, DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        var item = await database.PlanItems
            .Include(item => item.Versions)
            .SingleOrDefaultAsync(
                item => item.Id == itemId && item.PatientId == patientId && item.Kind == kind
                    && item.DeletedAt == null,
                cancellationToken)
            ?? throw ApiError.NotFound();
        return item.Version == version
            ? item
            : throw new ApiError(
                409, "conflict", "Alguém alterou este item antes de você. Confira e tente de novo.",
                PlanQueries.View(item, now));
    }

    /// <summary>A mudança mais nova vence as agendadas para depois dela.</summary>
    public static IEnumerable<PlanItemVersion> Superseded(
        PlanItem item, DateTimeOffset effectiveFrom, DateTimeOffset now) =>
        item.Versions.Where(version => version.SupersededAt is null
            && version.EffectiveFrom > now && version.EffectiveFrom >= effectiveFrom);

    private static void CheckAllergy(PlanData data, Patient patient)
    {
        if (data is MedicationData && PlanRules.FindAllergy(data.Name, patient.Allergies) is { } allergy)
        {
            throw new ApiError(409, "allergy_match", "A ficha registra uma alergia a este remédio.")
            {
                Extensions = { ["allergy"] = allergy },
            };
        }
    }

    private static string Serialize(PlanData data) => JsonSerializer.Serialize<object>(data, ApiJson.Options);

    private static async Task SaveVersionAsync(
        ZelarDbContext database, Patient patient, PlanItem item, PlanItemVersion? previous, PlanAction action,
        PlanItemStatus status, string? suspendedReason, string data, DateTimeOffset effectiveFrom, Guid userId,
        DateTimeOffset now, CancellationToken cancellationToken)
    {
        var before = previous is null ? null : PlanQueries.Fields(previous);
        foreach (var scheduled in Superseded(item, effectiveFrom, now))
        {
            scheduled.SupersededAt = now;
        }

        var version = new PlanItemVersion
        {
            PlanItemId = item.Id,
            PlanVersion = ++patient.PlanVersion,
            EffectiveFrom = effectiveFrom,
            AnchorDate = AnchorDate(item.Kind, data, previous, effectiveFrom, patient.TimeZone),
            AuthorUserId = userId,
            CreatedAt = now,
            Action = action,
            Status = status,
            SuspendedReason = suspendedReason,
            Data = data,
            PreviousId = previous?.Id,
        };
        database.Add(version);
        // A linha do item muda em toda mudança, e com ela a versão que o cliente devolve.
        if (database.Entry(item).State != EntityState.Added)
        {
            database.Entry(item).Property(entity => entity.DeletedAt).IsModified = true;
        }

        database.AddAudit(
            patient.Id, userId,
            action switch
            {
                PlanAction.Created => "create",
                PlanAction.Changed => "update",
                PlanAction.Suspended => "suspend",
                PlanAction.Reactivated => "reactivate",
                _ => "delete",
            },
            nameof(PlanItem), item.Id, now, before,
            action == PlanAction.Deleted ? null : PlanQueries.Fields(version));
        await Notifier.PlanChangedAsync(database, item, version, now, cancellationToken);

        await database.SaveNewAsync("PK_PlanItems", cancellationToken);
    }

    /// <summary>"A cada X horas" conta desde o dia em que este horário passou a valer.</summary>
    private static DateOnly? AnchorDate(
        PlanItemKind kind, string data, PlanItemVersion? previous, DateTimeOffset effectiveFrom, string timeZone)
    {
        if (PlanQueries.Read(kind, data) is not MedicationData { Schedule: Interval interval })
        {
            return null;
        }

        if (previous is not null && previous.EffectiveFrom <= effectiveFrom
            && PlanQueries.Read(kind, previous.Data) is MedicationData { Schedule: Interval before }
            && before == interval)
        {
            return previous.AnchorDate;
        }

        return PatientTime.ToDate(effectiveFrom, timeZone);
    }
}
