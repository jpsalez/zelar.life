using Microsoft.EntityFrameworkCore;
using Zelar.Api.Common;
using Zelar.Api.Data;
using Zelar.Api.Modules.Patients;
using Zelar.Api.Modules.Shifts;
using Zelar.Api.Modules.Team;

namespace Zelar.Api.Modules.Inbox;

public static partial class Notifier
{
    public const string EmergencyKeyPrefix = "emergency:";

    /// <summary>Cada disparo, juntado ou não, tem os seus avisos.</summary>
    public static string EmergencyKey(Guid emergencyId) => $"{EmergencyKeyPrefix}{emergencyId}";

    /// <summary>
    /// Familiares, responsáveis e quem está em turno, menos quem disparou (contrato 6). O disparo juntado avisa de
    /// novo sobre a emergência aberta. O que chega já encerrado só informa. O texto não leva o motivo, que é dado
    /// de saúde.
    /// </summary>
    public static async Task EmergencyAsync(
        ZelarDbContext database, Emergency.Emergency emergency, Patient patient, DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        var onShift = await database.Shifts.Active()
            .Where(shift => shift.PatientId == patient.Id)
            .Select(shift => shift.UserId)
            .ToListAsync(cancellationToken);
        var members = await database.Memberships.AsNoTracking()
            .Where(member => member.PatientId == patient.Id && member.RemovedAt == null
                && member.UserId != emergency.TriggeredByUserId)
            .ToListAsync(cancellationToken);
        var recipients = members
            .Where(member => member.Roles.Contains(Role.Responsible) || member.Roles.Contains(Role.Family)
                || onShift.Contains(member.UserId))
            .Select(member => member.UserId)
            .ToList();
        var subjectId = (emergency.MergedIntoId ?? emergency.Id).ToString();
        if (emergency.MergedIntoId is not null)
        {
            // O aviso novo substitui o anterior de quem o recebe.
            foreach (var recipient in recipients)
            {
                await ResolveAsync(
                    database, SubjectTypes.Emergency, [subjectId], now, cancellationToken, recipient: recipient);
            }
        }

        var isOpen = emergency.ClosedAt is null;
        var startedAt = PatientTime.Clock(emergency.StartedAt, patient.TimeZone);
        var (title, detail) = isOpen
            ? ($"Emergência: {patient.Nickname}",
                $"{await NameAsync(database, emergency.TriggeredByUserId, cancellationToken)} pediu ajuda às "
                    + $"{startedAt}.")
            : ($"Emergência às {startedAt}, enviada às {PatientTime.Clock(now, patient.TimeZone)}",
                $"{patient.Nickname}: já foi encerrada.");
        await NotifyAsync(
            database,
            new(patient.Id, InboxKind.Emergency, SubjectTypes.Emergency, subjectId,
                EmergencyKey(emergency.Id), title, detail, emergency.StartedAt, Pending: isOpen),
            recipients, now, cancellationToken);
    }
}
