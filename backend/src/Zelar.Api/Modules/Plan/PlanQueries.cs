using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using Zelar.Api.Common;
using Zelar.Api.Data;
using Zelar.Api.Modules.Patients;
using Zelar.Api.Modules.Team;

namespace Zelar.Api.Modules.Plan;

/// <summary>Leituras do plano, usadas pelos endpoints, pela ficha e pela exportação.</summary>
public static class PlanQueries
{
    public static PlanData Read(PlanItemKind kind, string data) => kind == PlanItemKind.Medication
        ? JsonSerializer.Deserialize<MedicationData>(data, ApiJson.Options)!
        : JsonSerializer.Deserialize<RoutineItemData>(data, ApiJson.Options)!;

    /// <summary>Os campos de uma versão, como o item aparece na API e na auditoria.</summary>
    public static JsonObject Fields(PlanItemVersion version)
    {
        var fields = JsonNode.Parse(version.Data)!.AsObject();
        fields["status"] = JsonSerializer.SerializeToNode(version.Status, ApiJson.Options);
        if (version.SuspendedReason is not null)
        {
            fields["suspendedReason"] = version.SuspendedReason;
        }

        fields["effectiveFrom"] = version.EffectiveFrom;
        return fields;
    }

    /// <summary>O vigente, com a próxima mudança à parte; um item que ainda não começou aparece como será.</summary>
    public static JsonObject View(PlanItem item, DateTimeOffset now)
    {
        var upcoming = PlanRules.Upcoming(item.Versions, now);
        var view = Fields(PlanRules.InForce(item.Versions, now) ?? upcoming!);
        view["id"] = item.Id;
        view["createdAt"] = item.CreatedAt;
        view["version"] = item.Version;
        if (upcoming is not null)
        {
            view["upcoming"] = Fields(upcoming);
        }

        return view;
    }

    /// <summary>O plano como a tela e o aparelho sem internet o recebem.</summary>
    public static async Task<CarePlan> CurrentAsync(
        ZelarDbContext database, Patient patient, Guid viewerId, DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        var all = await ItemsAsync(database, patient.Id, cancellationToken);
        var unseen = await PlanChanges.UnseenAsync(database, viewerId, patient.Id, all, now, cancellationToken);
        var today = PatientTime.ToDate(now, patient.TimeZone);
        var items = all.Where(item => item.DeletedAt is null && !(PlanRules.OnceDate(item) < today))
            .ToLookup(item => item.Kind);
        var organizes = (await PatientAccess.RolesAsync(database, viewerId, patient.Id, cancellationToken))
            .Contains(Role.Responsible);
        return new(
            patient.PlanVersion,
            [.. items[PlanItemKind.Medication].Select(item => MedicationView(item, unseen, now))],
            [.. items[PlanItemKind.Routine].Select(item => RoutineView(item, viewerId, organizes, now))],
            await NotesAsync(database, patient.Id, cancellationToken),
            await ContactsAsync(database, patient.Id, cancellationToken));
    }

    private static JsonObject MedicationView(
        PlanItem item, Dictionary<Guid, Guid> unseen, DateTimeOffset now)
    {
        var view = View(item, now);
        if (unseen.TryGetValue(item.Id, out var versionId))
        {
            view["unseenChangeId"] = versionId;
        }

        return view;
    }

    /// <summary>A de um dia só diz se quem lê pode mudar ou apagar.</summary>
    private static JsonObject RoutineView(PlanItem item, Guid viewerId, bool organizes, DateTimeOffset now)
    {
        var view = View(item, now);
        if (PlanRules.OnceDate(item) is not null)
        {
            view["canEdit"] = organizes || item.CreatedByUserId == viewerId;
        }

        return view;
    }

    /// <summary>Um item do paciente, inclusive excluído.</summary>
    public static async Task<PlanItem> ItemAsync(
        ZelarDbContext database, Guid patientId, Guid itemId, CancellationToken cancellationToken) =>
        await database.PlanItems
            .Include(item => item.Versions)
            .SingleOrDefaultAsync(item => item.Id == itemId && item.PatientId == patientId, cancellationToken)
        ?? throw ApiError.NotFound();

    /// <summary>O que o item dizia num instante; antes de começar, a primeira versão.</summary>
    public static PlanData At(PlanItem item, DateTimeOffset at) =>
        Read(item.Kind, PlanRules.InForceOrFirst(item.Versions, at).Data);

    public static Task<List<PlanItem>> ItemsAsync(
        ZelarDbContext database, Guid patientId, CancellationToken cancellationToken) =>
        database.PlanItems
            .Include(item => item.Versions)
            .Where(item => item.PatientId == patientId)
            .OrderBy(item => item.CreatedAt).ThenBy(item => item.Id)
            .ToListAsync(cancellationToken);

    public static async Task<CareNoteResponse[]> NotesAsync(
        ZelarDbContext database, Guid patientId, CancellationToken cancellationToken) =>
        [.. (await database.CareNotes
            .Where(note => note.PatientId == patientId)
            .OrderBy(note => note.Id)
            .ToListAsync(cancellationToken)).Select(CareNoteResponse.From)];

    public static async Task<ContactResponse[]> ContactsAsync(
        ZelarDbContext database, Guid patientId, CancellationToken cancellationToken) =>
        [.. (await database.Contacts
            .Where(contact => contact.PatientId == patientId)
            .OrderBy(contact => contact.Id)
            .ToListAsync(cancellationToken)).Select(ContactResponse.From)];

    /// <summary>Os horários das refeições em vigor, como a ficha mostra: "07:30, 12:00 e 19:30".</summary>
    public static async Task<string> MealsAsync(
        ZelarDbContext database, Guid patientId, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var items = await ItemsAsync(database, patientId, cancellationToken);
        var times = items
            .Where(item => item.Kind == PlanItemKind.Routine && item.DeletedAt is null
                && PlanRules.OnceDate(item) is null)
            .Select(item => PlanRules.InForce(item.Versions, now))
            .Where(version => version is { Status: PlanItemStatus.Active })
            .Select(version => (RoutineItemData)Read(PlanItemKind.Routine, version!.Data))
            .Where(routine => routine.Type == RoutineType.Meal)
            .Select(routine => routine.Timing is FixedTime fixedTime ? fixedTime.Time : ((TimeWindow)routine.Timing).From)
            .Distinct()
            .Order(StringComparer.Ordinal);
        return PlanText.JoinList([.. times]);
    }

    public static async Task<PlanExport> ExportAsync(
        ZelarDbContext database, Patient patient, CancellationToken cancellationToken)
    {
        var items = await ItemsAsync(database, patient.Id, cancellationToken);
        var authorIds = items.SelectMany(item => item.Versions).Select(version => version.AuthorUserId).Distinct();
        var authors = await database.Users
            .Where(user => authorIds.Contains(user.Id))
            .ToDictionaryAsync(user => user.Id, user => user.Name, cancellationToken);
        return new(
            patient.PlanVersion,
            [.. items.Select(item => new ExportedPlanItem(
                item.Id, item.Kind, item.CreatedAt, item.DeletedAt,
                [.. item.Versions.OrderBy(version => version.PlanVersion).Select(version => new ExportedPlanVersion(
                    version.PlanVersion, version.Action, version.Status, version.SuspendedReason,
                    version.EffectiveFrom, version.AnchorDate, version.CreatedAt, version.SupersededAt,
                    authors.GetValueOrDefault(version.AuthorUserId), JsonNode.Parse(version.Data)!))]))],
            await NotesAsync(database, patient.Id, cancellationToken),
            await ContactsAsync(database, patient.Id, cancellationToken));
    }
}
