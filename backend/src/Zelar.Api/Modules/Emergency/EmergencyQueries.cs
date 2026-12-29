using Microsoft.EntityFrameworkCore;
using Zelar.Api.Common;
using Zelar.Api.Data;
using Zelar.Api.Modules.Inbox;
using Zelar.Api.Modules.Patients;
using Zelar.Api.Modules.Plan;
using Zelar.Api.Modules.Records;
using Zelar.Api.Modules.Shifts;
using Zelar.Api.Modules.Team;

namespace Zelar.Api.Modules.Emergency;

public static class EmergencyQueries
{
    /// <summary>A aberta do paciente; há no máximo uma.</summary>
    public static IQueryable<Emergency> Open(this IQueryable<Emergency> emergencies, Guid patientId) =>
        emergencies.Where(emergency => emergency.PatientId == patientId && emergency.ClosedAt == null
            && emergency.MergedIntoId == null);

    /// <summary>
    /// Os disparos, juntados ou não, de emergência aberta que ninguém respondeu depois deles (contrato 7.3).
    /// </summary>
    public static IQueryable<Emergency> Unanswered(this ZelarDbContext database) =>
        database.Emergencies.Where(sent => sent.ClosedAt == null && database.Emergencies.Any(
            target => target.Id == (sent.MergedIntoId ?? sent.Id) && target.ClosedAt == null
                && !target.Responses.Any(response => response.At >= sent.ReceivedAt)));

    public static async Task<EmergencyView?> ActiveAsync(
        ZelarDbContext database, Guid viewerId, Guid patientId, CancellationToken cancellationToken)
    {
        var emergency = await database.Emergencies.AsNoTracking().Open(patientId)
            .Include(entity => entity.Responses)
            .SingleOrDefaultAsync(cancellationToken);
        if (emergency is null)
        {
            return null;
        }

        var roles = await PatientAccess.RolesAsync(database, viewerId, patientId, cancellationToken);
        return await ViewAsync(database, emergency, viewerId, roles, accessRemoved: false, cancellationToken);
    }

    /// <summary>Quem recebeu o alarme é quem tem o aviso na Caixa.</summary>
    public static Task<Guid[]> RecipientsAsync(
        ZelarDbContext database, Guid emergencyId, CancellationToken cancellationToken) =>
        NoticesOf(database, emergencyId).Select(item => item.RecipientUserId).ToArrayAsync(cancellationToken);

    private static IQueryable<InboxItem> NoticesOf(ZelarDbContext database, Guid emergencyId) =>
        database.InboxItems.Where(
            item => item.SubjectType == SubjectTypes.Emergency && item.SubjectId == emergencyId.ToString());

    /// <summary>Se o pedido de outra pessoa, juntado a esta, continua de pé.</summary>
    public static Task<bool> OthersJoinedAsync(
        ZelarDbContext database, Guid emergencyId, Guid userId, CancellationToken cancellationToken) =>
        database.Emergencies.AnyAsync(
            emergency => emergency.MergedIntoId == emergencyId && emergency.ClosedAt == null
                && emergency.TriggeredByUserId != userId,
            cancellationToken);

    /// <summary>Quem recebeu o alarme ou, sem ter disparado, está em turno agora.</summary>
    public static async Task<bool> MayRespondAsync(
        ZelarDbContext database, Emergency emergency, Guid userId, CancellationToken cancellationToken) =>
        (await RecipientsAsync(database, emergency.Id, cancellationToken)).Contains(userId)
        || (emergency.TriggeredByUserId != userId && await database.Shifts.Active().AnyAsync(
            shift => shift.PatientId == emergency.PatientId && shift.UserId == userId, cancellationToken));

    /// <summary>A quem perdeu o acesso não vão as respostas nem o encerramento (contrato 1.7).</summary>
    public static async Task<EmergencyView> ViewAsync(
        ZelarDbContext database, Emergency emergency, Guid viewerId, Role[] roles, bool accessRemoved,
        CancellationToken cancellationToken)
    {
        var names = await NamesAsync(database, [emergency], cancellationToken);
        var open = emergency.ClosedAt is null && !accessRemoved;
        var ringing = open && !emergency.Responses.Exists(response => response.At >= emergency.RangAt);
        var canRespond = open && await MayRespondAsync(database, emergency, viewerId, cancellationToken);
        // Os avisos do último toque nasceram no instante dele.
        var nobodyNotified = !accessRemoved && !await NoticesOf(database, emergency.Id)
            .AnyAsync(item => item.CreatedAt == emergency.RangAt, cancellationToken);
        var emailFailed = !accessRemoved && await NoticesOf(database, emergency.Id).AnyAsync(
            item => database.Deliveries.Any(delivery => delivery.InboxItemId == item.Id
                && delivery.Channel == DeliveryChannel.Email && delivery.Status == DeliveryStatus.Failed),
            cancellationToken);
        var canClose = open && EmergencyRules.MayClose(emergency, viewerId, roles, EmergencyOutcome.Resolved);
        var canMarkMistake = canClose
            || (open && EmergencyRules.MayClose(emergency, viewerId, roles, EmergencyOutcome.Mistake)
                && !await OthersJoinedAsync(database, emergency.Id, viewerId, cancellationToken));
        ResponderView[] responders = accessRemoved
            ? []
            :
            [
                .. emergency.Responses.OrderBy(response => response.At).Select(response =>
                    new ResponderView(FirstName(names[response.UserId]), response.Action, response.At)),
            ];
        var notified = accessRemoved
            ? []
            : await NotifiedAsync(database, emergency, cancellationToken);
        var closed = accessRemoved || emergency.ClosedAt is not { } closedAt
            ? null
            : new ClosureView(emergency.Outcome!.Value, FirstName(names[emergency.ClosedByUserId!.Value]), closedAt);
        return new(
            emergency.Id, emergency.PatientId, emergency.Reason, emergency.Source,
            FirstName(names[emergency.TriggeredByUserId]), emergency.StartedAt, emergency.ReceivedAt,
            emergency.CheckClock, emergency.RangAt, ringing, responders, notified, emergency.EscalatedAt, closed,
            nobodyNotified, emailFailed,
            IsMine: emergency.TriggeredByUserId == viewerId,
            canRespond, canClose, canMarkMistake);
    }

    /// <summary>
    /// Vale o aviso do último toque que a pessoa recebeu; responder depois dele também é ter visto.
    /// </summary>
    private static async Task<NotifiedView[]> NotifiedAsync(
        ZelarDbContext database, Emergency emergency, CancellationToken cancellationToken)
    {
        var notices = await (
            from item in NoticesOf(database, emergency.Id)
            join user in database.Users on item.RecipientUserId equals user.Id
            select new { item.RecipientUserId, user.Name, item.CreatedAt, item.SeenAt })
            .ToListAsync(cancellationToken);
        return
        [
            .. notices.GroupBy(notice => notice.RecipientUserId)
                .Select(group => group.MaxBy(notice => notice.CreatedAt)!)
                .OrderBy(notice => notice.Name)
                .Select(notice => new NotifiedView(
                    FirstName(notice.Name),
                    notice.SeenAt ?? emergency.Responses.Find(response =>
                        response.UserId == notice.RecipientUserId && response.At >= notice.CreatedAt)?.At)),
        ];
    }

    /// <summary>
    /// Quem recebeu a aberta pelo app a viu; só a primeira vez grava. É secundário: a falha não derruba a leitura.
    /// </summary>
    public static async Task MarkSeenAsync(
        ZelarDbContext database, Guid viewerId, Guid patientId, DateTimeOffset now, ILogger logger,
        CancellationToken cancellationToken)
    {
        try
        {
            var open = database.Emergencies.Open(patientId).Select(emergency => emergency.Id.ToString());
            await database.InboxItems
                .Where(item => item.RecipientUserId == viewerId && item.SeenAt == null
                    && item.SubjectType == SubjectTypes.Emergency && open.Contains(item.SubjectId))
                .ExecuteUpdateAsync(update => update.SetProperty(item => item.SeenAt, now), cancellationToken);
        }
        catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
        {
            logger.LogWarning(
                "Falha ao marcar a emergência como vista no paciente {PatientId}: {Exception}", patientId,
                exception.GetType().Name);
        }
    }

    /// <summary>Contrato 7.5: o que quem socorre precisa, sem exigir consentimento.</summary>
    public static async Task<EmergencySheetData> SheetAsync(
        ZelarDbContext database, Patient patient, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var items = await PlanQueries.ItemsAsync(database, patient.Id, cancellationToken);
        var medications = items
            .Where(item => item.Kind == PlanItemKind.Medication && DayTasks.IsActiveAt(item, now))
            .Select(item => (MedicationData)PlanQueries.At(item, now))
            .Select(medication => $"{medication.Name} {medication.Strength}".Trim());
        string[] address = [patient.Street, patient.Complement, patient.City];
        return new(
            string.Join(", ", address.Where(part => part.Length > 0)), patient.Allergies, [.. medications],
            await PlanQueries.ContactsAsync(database, patient.Id, cancellationToken));
    }

    public static async Task<ExportedEmergency[]> ExportAsync(
        ZelarDbContext database, Guid patientId, CancellationToken cancellationToken)
    {
        var emergencies = await database.Emergencies.AsNoTracking()
            .Where(emergency => emergency.PatientId == patientId)
            .Include(emergency => emergency.Responses)
            .OrderBy(emergency => emergency.ReceivedAt).ThenBy(emergency => emergency.Id)
            .ToListAsync(cancellationToken);
        var names = await NamesAsync(database, emergencies, cancellationToken);
        return
        [
            .. emergencies.Select(emergency => new ExportedEmergency(
                emergency.Id, names[emergency.TriggeredByUserId], emergency.Reason, emergency.Source,
                emergency.StartedAt, emergency.ReceivedAt, emergency.CheckClock, emergency.EscalatedAt,
                emergency.ClosedAt, emergency.ClosedByUserId is { } closer ? names[closer] : null, emergency.Outcome,
                emergency.MergedIntoId,
                [.. emergency.Responses.OrderBy(response => response.At).Select(response => new ExportedResponse(
                    names[response.UserId], response.Action, response.At, response.ReceivedAt))])),
        ];
    }

    private static Task<Dictionary<Guid, string>> NamesAsync(
        ZelarDbContext database, IReadOnlyCollection<Emergency> emergencies, CancellationToken cancellationToken)
    {
        var ids = emergencies
            .SelectMany(emergency => emergency.Responses.Select(response => response.UserId)
                .Append(emergency.TriggeredByUserId)
                .Append(emergency.ClosedByUserId ?? emergency.TriggeredByUserId))
            .Distinct()
            .ToList();
        return database.Users
            .Where(user => ids.Contains(user.Id))
            .ToDictionaryAsync(user => user.Id, user => user.Name, cancellationToken);
    }

    private static string FirstName(string name) => name.Split(' ')[0];
}
