using Microsoft.EntityFrameworkCore;
using Zelar.Api.Common;
using Zelar.Api.Data;
using Zelar.Api.Modules.Inbox;
using Zelar.Api.Modules.Patients;
using Zelar.Api.Modules.Records;

namespace Zelar.Api.Modules.Shifts;

/// <summary>"Me prontifico": pedir, aprovar ou recusar e desistir.</summary>
public static class ShiftRequestWriter
{
    /// <returns><c>Created</c> é falso quando o mesmo pedido já existia.</returns>
    public static async Task<(ShiftRequest Request, bool Created)> VolunteerAsync(
        ZelarDbContext database, Guid userId, Guid patientId, VolunteerRequest input, DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        var period = new TimeRange(input.Start.ToUniversalTime(), input.End.ToUniversalTime());
        ScheduleRules.CheckPeriod(period.Start, period.End);
        if (input.Id == Guid.Empty)
        {
            throw RecordRules.Invalid();
        }

        await using var transaction = await database.BeginOrJoinAsync(cancellationToken);
        var patient = await PatientAccess.LockAsync(
            database, userId, patientId, Permission.VolunteerForShift, cancellationToken);
        if (await FindRepeatedAsync(database, userId, patientId, input.Id, period, now, cancellationToken)
            is { } repeated)
        {
            return (repeated, false);
        }

        await RequireVacantAsync(database, patient, period, now, cancellationToken);
        var request = NewRequest(input.Id, patientId, userId, period, now);
        database.Add(request);
        database.AddAudit(patientId, userId, "create", nameof(ShiftRequest), request.Id, now);
        await Notifier.ShiftRequestedAsync(database, request, now, cancellationToken);
        await database.SaveNewAsync("PK_ShiftRequests", cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return (request, true);
    }

    public static async Task<ShiftRequest> AnswerAsync(
        ZelarDbContext database, Guid actorId, Guid patientId, Guid requestId, ShiftRequestAnswer answer,
        DateTimeOffset now, CancellationToken cancellationToken)
    {
        RecordRules.CheckLength(answer.Note);
        await using var transaction = await database.BeginOrJoinAsync(cancellationToken);
        var patient = await PatientAccess.LockAsync(
            database, actorId, patientId, Permission.Edit, cancellationToken);
        var request = await FindAsync(database, patientId, requestId, cancellationToken);
        var decision = answer.Accept ? ShiftRequestStatus.Accepted : ShiftRequestStatus.Declined;
        if (request.Status == decision)
        {
            return request;
        }

        if (request.Status != ShiftRequestStatus.Pending || request.ExpiresAt <= now)
        {
            throw Closed();
        }

        if (answer.Accept)
        {
            await ApproveAsync(database, actorId, patient, request, now, cancellationToken);
        }

        request.Note = answer.Note;
        await DecideAsync(database, request, decision, actorId, now, cancellationToken);
        await database.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return request;
    }

    public static async Task CancelAsync(
        ZelarDbContext database, Guid userId, Guid patientId, Guid requestId, DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        await using var transaction = await database.BeginOrJoinAsync(cancellationToken);
        await PatientAccess.LockAsync(database, userId, patientId, Permission.View, cancellationToken);
        var request = await FindAsync(database, patientId, requestId, cancellationToken);
        if (request.UserId != userId)
        {
            throw new ApiError(403, "forbidden", "Só quem pediu pode desistir do pedido.");
        }

        if (request.Status == ShiftRequestStatus.Canceled)
        {
            return;
        }

        if (request.Status != ShiftRequestStatus.Pending)
        {
            throw Closed();
        }

        request.Status = ShiftRequestStatus.Canceled;
        database.AddAudit(patientId, userId, "cancel", nameof(ShiftRequest), request.Id, now);
        await Notifier.RequestsClosedAsync(database, [request], now, cancellationToken);
        await database.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
    }

    /// <summary>Desfaz a aprovação ou a recusa; os pedidos recusados junto continuam recusados.</summary>
    public static async Task ReopenAsync(
        ZelarDbContext database, Guid actorId, Guid patientId, Guid requestId, DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        await using var transaction = await database.BeginOrJoinAsync(cancellationToken);
        var patient = await PatientAccess.LockAsync(
            database, actorId, patientId, Permission.Edit, cancellationToken);
        var request = await FindAsync(database, patientId, requestId, cancellationToken);
        await RevertAsync(database, actorId, patient, request, now, cancellationToken);
        request.Status = ShiftRequestStatus.Pending;
        (request.DecidedByUserId, request.DecidedAt, request.ShiftId, request.Note) = (null, null, null, null);
        database.AddAudit(patientId, actorId, "reopen", nameof(ShiftRequest), request.Id, now);
        var subject = request.Id.ToString();
        await Notifier.RetractAsync(
            database, SubjectTypes.ShiftRequest, subject, InboxKind.RequestAnswered, cancellationToken);
        await Notifier.ReopenAsync(
            database, patientId, SubjectTypes.ShiftRequest, subject, InboxKind.VolunteerRequested,
            cancellationToken);
        await database.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
    }

    /// <summary>Desfaz o efeito da resposta, se o mundo ainda for o que ela deixou.</summary>
    private static async Task RevertAsync(
        ZelarDbContext database, Guid actorId, Patient patient, ShiftRequest request, DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        var shift = request.ShiftId is { } shiftId
            ? await ScheduleWriter.FindAsync(database, patient.Id, shiftId, cancellationToken)
            : null;
        var repeated = await database.ShiftRequests.AnyAsync(
            other => other.PatientId == patient.Id && other.UserId == request.UserId && other.Start == request.Start
                && other.End == request.End && other.Status == ShiftRequestStatus.Pending,
            cancellationToken);
        // Turno iniciado, cancelado ou trocado já não é o que a aprovação criou.
        if (request.DecidedByUserId != actorId || request.ExpiresAt <= now || shift?.StartedAt is not null
            || shift?.CanceledAt is not null || repeated)
        {
            throw UndoExpired();
        }

        if (shift is not null)
        {
            ShiftRules.Cancel(database, shift, CancelReason.Removed, actorId, now);
            return;
        }

        // Depois da recusa, o horário pode ter sido preenchido e quem pediu, saído.
        await ScheduleWriter.RequireMemberAsync(database, patient.Id, request.UserId, cancellationToken);
        await RequireVacantAsync(database, patient, Remaining(request, now), now, cancellationToken);
    }

    /// <summary>O que ainda falta do horário pedido: o vago em andamento pode ser aprovado bem depois do início.</summary>
    private static TimeRange Remaining(ShiftRequest request, DateTimeOffset now) =>
        new(request.Start <= now ? PatientTime.ToMinute(now) : request.Start, request.End);

    public static ApiError UndoExpired() => new(409, "undo_expired", "Não dá mais para desfazer.");

    /// <summary>O reenvio do mesmo id, ou um pedido igual ainda pendente.</summary>
    private static async Task<ShiftRequest?> FindRepeatedAsync(
        ZelarDbContext database, Guid userId, Guid patientId, Guid id, TimeRange period, DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        if (await database.ShiftRequests.SingleOrDefaultAsync(entity => entity.Id == id, cancellationToken)
            is { } sameId)
        {
            return sameId.PatientId == patientId && sameId.UserId == userId ? sameId : throw ClientIds.InUse();
        }

        // Em andamento, o início é o "agora" de cada tela: vale o pedido já feito para o mesmo fim.
        var ongoing = ScheduleRules.IsOngoing(period, now);
        var pending = await database.ShiftRequests.FirstOrDefaultAsync(
            entity => entity.PatientId == patientId && entity.UserId == userId
                && (entity.Start == period.Start || (ongoing && entity.Start <= now))
                && entity.End == period.End && entity.Status == ShiftRequestStatus.Pending,
            cancellationToken);
        if (pending is null || pending.ExpiresAt > now)
        {
            return pending;
        }

        // Vencido que o job ainda não marcou: sai do índice antes de entrar o novo.
        pending.Status = ShiftRequestStatus.Expired;
        await Notifier.RequestsClosedAsync(database, [pending], now, cancellationToken);
        await database.SaveChangesAsync(cancellationToken);
        return null;
    }

    private static ShiftRequest NewRequest(Guid id, Guid patientId, Guid userId, TimeRange period, DateTimeOffset now)
    {
        // Com o vago em andamento não há 6 h de antecedência: o pedido vale até ele acabar.
        var expiresAt = ScheduleRules.IsOngoing(period, now)
            ? period.End
            : ScheduleRules.RequestExpiry(now, period.Start);
        return expiresAt <= now
            ? throw new ApiError(
                409, "request_too_late",
                "Faltam menos de 6 horas. Combine direto com quem organiza o cuidado, que pode escalar você.")
            : new()
            {
                Id = id,
                PatientId = patientId,
                UserId = userId,
                Start = period.Start,
                End = period.End,
                CreatedAt = now,
                ExpiresAt = expiresAt,
            };
    }

    /// <summary>Cria o turno já confirmado e recusa os outros pedidos para o mesmo horário.</summary>
    private static async Task ApproveAsync(
        ZelarDbContext database, Guid actorId, Patient patient, ShiftRequest request, DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        var period = Remaining(request, now);
        await RequireVacantAsync(database, patient, period, now, cancellationToken);
        var input = new ShiftInput(request.UserId, period.Start, period.End, new NoRepeat());
        var shift = (await ScheduleWriter.AddAsync(database, actorId, patient, input, now, cancellationToken))[0];
        // Quem pediu já confirmou ao pedir.
        shift.ConfirmedAt = now;
        request.ShiftId = shift.Id;

        var others = await database.ShiftRequests
            .Where(other => other.PatientId == patient.Id && other.Id != request.Id
                && other.Status == ShiftRequestStatus.Pending && other.Start < request.End
                && other.End > request.Start)
            .ToListAsync(cancellationToken);
        foreach (var other in others)
        {
            await DecideAsync(database, other, ShiftRequestStatus.Declined, actorId, now, cancellationToken);
        }
    }

    private static async Task DecideAsync(
        ZelarDbContext database, ShiftRequest request, ShiftRequestStatus decision, Guid actorId,
        DateTimeOffset now, CancellationToken cancellationToken)
    {
        request.Status = decision;
        request.DecidedByUserId = actorId;
        request.DecidedAt = now;
        database.AddAudit(
            request.PatientId, actorId, "decide", nameof(ShiftRequest), request.Id, now,
            after: new { request.Status, request.ShiftId });
        await Notifier.ShiftRequestAnsweredAsync(database, request, now, cancellationToken);
    }

    private static async Task RequireVacantAsync(
        ZelarDbContext database, Patient patient, TimeRange period, DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        if ((period.Start <= now && !ScheduleRules.IsOngoing(period, now))
            || !await ScheduleQueries.IsVacantAsync(database, patient, period, now, cancellationToken))
        {
            throw new ApiError(409, "not_vacant", "Este horário não está mais vago.");
        }
    }

    private static async Task<ShiftRequest> FindAsync(
        ZelarDbContext database, Guid patientId, Guid requestId, CancellationToken cancellationToken) =>
        await database.ShiftRequests.SingleOrDefaultAsync(
            request => request.PatientId == patientId && request.Id == requestId, cancellationToken)
        ?? throw ApiError.NotFound();

    private static ApiError Closed() =>
        new(409, "request_closed", "Este pedido já foi respondido, cancelado ou venceu.");
}
