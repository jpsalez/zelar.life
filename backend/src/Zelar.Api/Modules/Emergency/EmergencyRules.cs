using Microsoft.EntityFrameworkCore;
using Zelar.Api.Common;
using Zelar.Api.Data;
using Zelar.Api.Modules.Inbox;
using Zelar.Api.Modules.Team;

namespace Zelar.Api.Modules.Emergency;

/// <summary>Disparar, atender e encerrar. Nada aqui exige consentimento nem turno (contrato 7).</summary>
public static partial class EmergencyRules
{
    public static async Task<EmergencyView> RespondAsync(
        ZelarDbContext database, Guid userId, Guid patientId, Guid emergencyId, RespondEmergencyRequest request,
        DateTimeOffset now, CancellationToken cancellationToken)
    {
        await using var transaction = await database.Database.BeginTransactionAsync(cancellationToken);
        var (_, emergency, roles) = await LockAndFindAsync(
            database, userId, patientId, emergencyId, cancellationToken);
        if (!await EmergencyQueries.MayRespondAsync(database, emergency, userId, cancellationToken))
        {
            throw new ApiError(403, "forbidden", "Só quem recebeu o alarme ou está em turno pode responder.");
        }

        var current = emergency.Responses.Find(response => response.UserId == userId);
        var advances = current is null || request.Action > current.Action;
        // Depois de o alarme tocar de novo, responder outra vez é o que o para.
        if (emergency.ClosedAt is null && (advances || current!.At < emergency.RangAt))
        {
            Answer(emergency, current, userId, request, now);
            // Só a resposta ao último toque o cala: uma atrasada, feita antes dele, não sabia dele.
            if (HappenedAt(request.At, now) >= emergency.RangAt)
            {
                await Notifier.SignalEmergencyAsync(
                    database, emergency.Id, PushSignal.StopAlarm, now, cancellationToken);
            }

            database.AddAudit(
                patientId, userId, "respond", nameof(Emergency), emergency.Id, now, after: new { request.Action });
            await database.SaveChangesAsync(cancellationToken);
        }

        var view = await EmergencyQueries.ViewAsync(
            database, emergency, userId, roles, accessRemoved: false, cancellationToken);
        if (advances && emergency.ClosedAt is not null)
        {
            throw Closed(view);
        }

        await transaction.CommitAsync(cancellationToken);
        return view;
    }

    public static async Task<EmergencyView> CloseAsync(
        ZelarDbContext database, Guid userId, Guid patientId, Guid emergencyId, CloseEmergencyRequest request,
        DateTimeOffset now, CancellationToken cancellationToken)
    {
        await using var transaction = await database.Database.BeginTransactionAsync(cancellationToken);
        var (addressed, target, roles) = await LockAndFindAsync(
            database, userId, patientId, emergencyId, cancellationToken);
        // "Foi engano" de um disparo juntado não encerra o pedido de outra pessoa.
        var closing = request.Outcome == EmergencyOutcome.Mistake ? addressed : target;
        if (!MayClose(closing, userId, roles, request.Outcome))
        {
            throw new ApiError(403, "forbidden", "Só quem atendeu ou quem organiza o cuidado pode encerrar.");
        }

        var alreadyClosed = closing.ClosedAt is not null;
        if (!alreadyClosed && !await StaysOpenAsync(database, closing, userId, roles, request, cancellationToken))
        {
            await EndAsync(database, closing, userId, request, now, cancellationToken);
            await database.SaveChangesAsync(cancellationToken);
        }

        var view = await EmergencyQueries.ViewAsync(
            database, target, userId, roles, accessRemoved: false, cancellationToken);
        if (alreadyClosed && closing.Outcome != request.Outcome)
        {
            throw Closed(view);
        }

        await transaction.CommitAsync(cancellationToken);
        return view;
    }

    /// <summary>"Resolvida" é de quem atendeu ou do responsável; "Foi engano", também de quem disparou.</summary>
    public static bool MayClose(Emergency emergency, Guid userId, Role[] roles, EmergencyOutcome outcome) =>
        roles.Contains(Role.Responsible)
        || emergency.Responses.Exists(response => response.UserId == userId)
        || (outcome == EmergencyOutcome.Mistake && emergency.TriggeredByUserId == userId);

    /// <summary>
    /// A aberta não se encerra por quem não sabia do último toque, nem vira engano de quem só disparou quando outra
    /// pessoa também pediu ajuda.
    /// </summary>
    /// <param name="ownResend">
    /// O reenvio de quem disparou: o "Foi engano" dele, dado antes de o primeiro envio chegar, é anterior ao toque
    /// do servidor e vale assim mesmo, se ninguém pediu ajuda de novo desde a chegada.
    /// </param>
    private static async Task<bool> StaysOpenAsync(
        ZelarDbContext database, Emergency closing, Guid userId, Role[] roles, CloseEmergencyRequest request,
        CancellationToken cancellationToken, bool ownResend = false)
    {
        if (closing.MergedIntoId is not null)
        {
            return false;
        }

        var mistake = request.Outcome == EmergencyOutcome.Mistake;
        var ownMistake = ownResend && mistake && closing.RangAt == closing.ReceivedAt;
        return (request.At < closing.RangAt && !ownMistake)
            || (mistake && !MayClose(closing, userId, roles, EmergencyOutcome.Resolved)
                && await EmergencyQueries.OthersJoinedAsync(database, closing.Id, userId, cancellationToken));
    }

    /// <returns>A emergência do id pedido e a que vale por ela, se foi juntada.</returns>
    private static async Task<(Emergency Addressed, Emergency Target, Role[] Roles)> LockAndFindAsync(
        ZelarDbContext database, Guid userId, Guid patientId, Guid emergencyId, CancellationToken cancellationToken)
    {
        await PatientAccess.LockAsync(database, userId, patientId, Permission.TriggerEmergency, cancellationToken);
        var roles = await PatientAccess.RolesAsync(database, userId, patientId, cancellationToken);
        var addressed = await database.Emergencies.Include(entity => entity.Responses)
            .SingleOrDefaultAsync(
                entity => entity.Id == emergencyId && entity.PatientId == patientId, cancellationToken)
            ?? throw ApiError.NotFound();
        return (addressed, await TargetOfAsync(database, addressed, cancellationToken), roles);
    }

    private static async Task<Emergency> TargetOfAsync(
        ZelarDbContext database, Emergency emergency, CancellationToken cancellationToken) =>
        emergency.MergedIntoId is { } targetId
            ? await database.Emergencies.Include(entity => entity.Responses)
                .SingleAsync(entity => entity.Id == targetId, cancellationToken)
            : emergency;

    private static void Answer(
        Emergency emergency, EmergencyResponse? current, Guid userId, RespondEmergencyRequest request,
        DateTimeOffset now)
    {
        var at = HappenedAt(request.At, now);
        if (current is null)
        {
            emergency.Responses.Add(new()
            {
                EmergencyId = emergency.Id,
                UserId = userId,
                Action = request.Action,
                At = at,
                ReceivedAt = now,
            });
            return;
        }

        current.Action = request.Action > current.Action ? request.Action : current.Action;
        current.At = at > current.At ? at : current.At;
        current.ReceivedAt = now;
    }

    private static async Task EndAsync(
        ZelarDbContext database, Emergency emergency, Guid userId, CloseEmergencyRequest request,
        DateTimeOffset now, CancellationToken cancellationToken)
    {
        MarkClosed(database, emergency, userId, request, now);
        await Notifier.SignalEmergencyAsync(
            database, emergency.Id, PushSignal.EmergencyClosed, now, cancellationToken);
        await Notifier.ResolveAsync(
            database, SubjectTypes.Emergency, [emergency.Id.ToString()], now, cancellationToken);
    }

    private static void MarkClosed(
        ZelarDbContext database, Emergency emergency, Guid userId, CloseEmergencyRequest request,
        DateTimeOffset now)
    {
        emergency.ClosedAt = HappenedAt(request.At, now);
        emergency.ClosedByUserId = userId;
        emergency.Outcome = request.Outcome;
        database.AddAudit(
            emergency.PatientId, userId, "close", nameof(Emergency), emergency.Id, now,
            after: new { emergency.Outcome });
    }

    // Nunca à frente do servidor: uma resposta no futuro calaria o próximo toque.
    private static DateTimeOffset HappenedAt(DateTimeOffset? at, DateTimeOffset now) =>
        at < now ? at.Value.ToUniversalTime() : now;

    private static ApiError Closed(EmergencyView current) =>
        new(409, "emergency_closed", "Esta emergência já foi encerrada.", current);
}
