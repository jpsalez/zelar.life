using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Zelar.Api.Common;
using Zelar.Api.Data;
using Zelar.Api.Modules.Inbox;
using Zelar.Api.Modules.Patients;
using Zelar.Api.Modules.Records;
using Zelar.Api.Modules.Team;

namespace Zelar.Api.Modules.Emergency;

public static partial class EmergencyRules
{
    private const int MaxReasonLength = 200;

    // A hora do fato vem do aparelho: sem prazo, quem foi removido tocaria o alarme para sempre.
    private static readonly TimeSpan RemovedMemberWindow = TimeSpan.FromHours(24);

    // Curta: passada, a aberta pode estar esquecida, e quem pede de novo tem de ser ouvido.
    private static readonly TimeSpan AskedRecently = TimeSpan.FromMinutes(10);

    private record Sender(Guid UserId, Role[] Roles, bool AccessRemoved);

    /// <summary>
    /// Quem foi removido ainda envia o fato anterior à remoção (contrato 10.7), sem ler nem mudar o que é dos
    /// outros. O aviso vai na mesma transação: um 201 sem ele faria o app crer que a família foi avisada.
    /// </summary>
    /// <param name="ringOnce">
    /// Quem pediu ajuda há pouco na emergência aberta não a toca de novo: recebe a aberta, e nada é gravado.
    /// </param>
    public static async Task<(EmergencyView View, bool Created)> TriggerAsync(
        ZelarDbContext database, Guid userId, Guid patientId, TriggerEmergencyRequest request,
        string? deviceTime, DateTimeOffset now, bool ringOnce, CancellationToken cancellationToken)
    {
        await using var transaction = await database.Database.BeginTransactionAsync(cancellationToken);
        var (patient, roles, removedAt) = await PatientAccess.LockToRecordAsync(
            database, userId, patientId, request.StartedAt, cancellationToken);
        if (now - removedAt > RemovedMemberWindow)
        {
            throw new ApiError(403, "forbidden", "Seu acesso foi removido há mais de 24 horas.");
        }

        var sender = new Sender(userId, removedAt is null ? roles : [], removedAt is not null);
        var emergency = await database.Emergencies.Include(entity => entity.Responses)
            .SingleOrDefaultAsync(entity => entity.Id == request.Id, cancellationToken);
        var created = false;
        if (emergency is null)
        {
            var asked = ringOnce ? await AskedByAsync(database, patientId, userId, now, cancellationToken) : null;
            (emergency, created) = asked is not null
                ? (asked, false)
                : await AddAsync(
                    database, patient, Build(userId, patientId, request, deviceTime, now), sender, request.Closed,
                    cancellationToken);
        }
        else if (emergency.PatientId == patientId && emergency.TriggeredByUserId == userId)
        {
            emergency = await ResendAsync(database, emergency, sender, request.Closed, now, cancellationToken);
        }
        else
        {
            throw ClientIds.InUse();
        }

        var view = await EmergencyQueries.ViewAsync(
            database, emergency, userId, sender.Roles, sender.AccessRemoved, cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return (view, created);
    }

    /// <summary>A aberta, se há pouco a pessoa a disparou ou juntou a ela um pedido ainda de pé.</summary>
    private static Task<Emergency?> AskedByAsync(
        ZelarDbContext database, Guid patientId, Guid userId, DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        var since = now - AskedRecently;
        return database.Emergencies.Open(patientId).Include(entity => entity.Responses)
            .SingleOrDefaultAsync(
                open => (open.TriggeredByUserId == userId && open.ReceivedAt > since)
                    || database.Emergencies.Any(joined => joined.MergedIntoId == open.Id && joined.ClosedAt == null
                        && joined.TriggeredByUserId == userId && joined.ReceivedAt > since),
                cancellationToken);
    }

    private static Emergency Build(
        Guid userId, Guid patientId, TriggerEmergencyRequest request, string? deviceTime, DateTimeOffset now)
    {
        var startedAt = request.StartedAt.ToUniversalTime();
        return new()
        {
            Id = request.Id,
            PatientId = patientId,
            TriggeredByUserId = userId,
            Reason = Shorten(request.Reason?.Trim() ?? ""),
            Source = request.Source,
            StartedAt = startedAt,
            ReceivedAt = now,
            RangAt = now,
            CheckClock = IsClockSuspect(deviceTime, startedAt, now),
        };
    }

    /// <summary>
    /// Como nos registros, sem o cabeçalho só a hora à frente do servidor marca; um cabeçalho ilegível também marca.
    /// Chega como texto para não barrar o disparo.
    /// </summary>
    private static bool IsClockSuspect(string? deviceTime, DateTimeOffset startedAt, DateTimeOffset now)
    {
        if (deviceTime is null)
        {
            return RecordRules.IsClockOff(null, startedAt, now);
        }

        return !DateTimeOffset.TryParse(
                deviceTime, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var sentAt)
            || RecordRules.IsClockOff(sentAt, startedAt, now);
    }

    /// <summary>
    /// Encerrada no aparelho só informa. Senão toca o alarme: o dela ou, com outra aberta, o da aberta, de novo.
    /// </summary>
    /// <returns>A que responde pelo disparo e se ele abriu uma nova.</returns>
    private static async Task<(Emergency Emergency, bool Created)> AddAsync(
        ZelarDbContext database, Patient patient, Emergency emergency, Sender sender, CloseEmergencyRequest? closed,
        CancellationToken cancellationToken)
    {
        var now = emergency.ReceivedAt;
        var active = await database.Emergencies.Open(patient.Id).Include(entity => entity.Responses)
            .SingleOrDefaultAsync(cancellationToken);
        database.Add(emergency);
        database.AddAudit(
            patient.Id, sender.UserId, "trigger", nameof(Emergency), emergency.Id, now,
            after: new { emergency.Source, emergency.StartedAt });
        var closesActive = active is not null && closed is not null && ResolvesActive(active, sender, closed);
        if (closesActive)
        {
            await EndAsync(database, active!, sender.UserId, closed!, now, cancellationToken);
        }

        if (closed is not null && (closesActive || MayClose(emergency, sender.UserId, sender.Roles, closed.Outcome)))
        {
            MarkClosed(database, emergency, sender.UserId, closed, now);
        }
        else if (active is not null)
        {
            emergency.MergedIntoId = active.Id;
            active.RangAt = now;
        }

        await Notifier.EmergencyAsync(database, emergency, patient, now, cancellationToken);
        await database.SaveNewAsync("PK_Emergencies", cancellationToken);
        var joined = emergency.MergedIntoId is not null;
        return (joined && !sender.AccessRemoved ? active! : emergency, !joined);
    }

    // Uma "Resolvida" feita antes do último toque não sabia dele.
    private static bool ResolvesActive(Emergency active, Sender sender, CloseEmergencyRequest closed) =>
        !sender.AccessRemoved && closed.Outcome == EmergencyOutcome.Resolved && closed.At >= active.RangAt
        && MayClose(active, sender.UserId, sender.Roles, closed.Outcome);

    /// <summary>
    /// O reenvio pode trazer o encerramento feito sem internet. "Foi engano" vale só para o próprio disparo, mesmo
    /// juntado a outro; "Resolvida" vale para a emergência que o recebeu.
    /// </summary>
    private static async Task<Emergency> ResendAsync(
        ZelarDbContext database, Emergency sent, Sender sender, CloseEmergencyRequest? closed, DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        var target = sender.AccessRemoved ? sent : await TargetOfAsync(database, sent, cancellationToken);
        if (closed is null)
        {
            return target;
        }

        var closing = closed.Outcome == EmergencyOutcome.Mistake ? sent : target;
        if (closing.ClosedAt is null && MayClose(closing, sender.UserId, sender.Roles, closed.Outcome)
            && !await StaysOpenAsync(
                database, closing, sender.UserId, sender.Roles, closed, cancellationToken, ownResend: true))
        {
            // Um encerramento anterior ao toque que a família ouviu vale a partir de agora.
            var ended = closed.At < closing.RangAt ? closed with { At = now } : closed;
            await EndAsync(database, closing, sender.UserId, ended, now, cancellationToken);
            await database.SaveChangesAsync(cancellationToken);
        }

        return target;
    }

    // Cortar um par substituto ao meio faria a gravação falhar.
    private static string Shorten(string reason) => reason.Length <= MaxReasonLength
        ? reason
        : reason[..(char.IsHighSurrogate(reason[MaxReasonLength - 1]) ? MaxReasonLength - 1 : MaxReasonLength)];
}
