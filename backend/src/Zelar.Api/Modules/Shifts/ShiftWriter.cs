using Microsoft.EntityFrameworkCore;
using Npgsql;
using Zelar.Api.Common;
using Zelar.Api.Data;
using Zelar.Api.Modules.Handoff;
using Zelar.Api.Modules.Inbox;
using Zelar.Api.Modules.Patients;
using Zelar.Api.Modules.Records;
using Zelar.Api.Modules.Team;

namespace Zelar.Api.Modules.Shifts;

/// <summary>Início e fim de turno. Ambos travam o paciente e podem chegar pela fila do aparelho.</summary>
public static class ShiftWriter
{
    private static readonly TimeSpan EarlyStart = TimeSpan.FromMinutes(30);

    /// <returns><c>Created</c> é falso no reenvio do mesmo início.</returns>
    public static async Task<(Shift Shift, bool Created)> StartAsync(
        ZelarDbContext database, Guid userId, Guid patientId, StartShiftRequest request, RecordOrigin origin,
        DateTimeOffset now, CancellationToken cancellationToken)
    {
        if (request.Id == Guid.Empty)
        {
            throw RecordRules.Invalid();
        }

        await using var transaction = await database.Database.BeginTransactionAsync(cancellationToken);
        var (patient, roles, removedAt) = await PatientAccess.LockToRecordAsync(
            database, userId, patientId, origin.FromOutbox ? request.CreatedAt.ToUniversalTime() : null,
            cancellationToken);
        if (await ExistingAsync(database, userId, patientId, request.Id, cancellationToken) is { } existing)
        {
            return (existing, false);
        }

        if (removedAt is null
            && await database.Shifts.Active().AnyAsync(entity => entity.UserId == userId, cancellationToken))
        {
            throw AlreadyActive();
        }

        var shift = await OpenAsync(database, userId, roles, patient, request, origin, now, cancellationToken);
        // Só a fila chega aqui: o turno de quem já foi removido nasce encerrado.
        if (removedAt is { } endedAt)
        {
            await ShiftRules.CloseBySystemAsync(database, shift, endedAt, now, cancellationToken);
        }

        if (shift.Unscheduled && Membership.IsProfessional(roles))
        {
            await Notifier.UnscheduledShiftAsync(database, shift, now, cancellationToken);
        }

        await SaveStartAsync(database, cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return (shift, true);
    }

    /// <summary>
    /// <paramref name="shiftId"/> também pode ser o id do início: quem iniciou sem internet um turno da escala não
    /// conhece o id dele.
    /// </summary>
    /// <returns><c>Ended</c> é falso no reenvio do mesmo fim.</returns>
    public static async Task<(Shift Shift, bool Ended)> EndAsync(
        ZelarDbContext database, Guid userId, Guid patientId, Guid shiftId, EndShiftRequest request,
        RecordOrigin origin, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var createdAt = request.CreatedAt.ToUniversalTime();
        await using var transaction = await database.Database.BeginTransactionAsync(cancellationToken);
        var (patient, roles, removedAt) = await PatientAccess.LockToRecordAsync(
            database, userId, patientId, origin.FromOutbox ? createdAt : null, cancellationToken);
        var shift = await FindAsync(database, patientId, shiftId, cancellationToken) ?? throw ApiError.NotFound();
        if (shift.UserId != userId && (removedAt is not null || !roles.Contains(Role.Responsible)))
        {
            throw new ApiError(403, "forbidden", "Só quem organiza o cuidado encerra o turno de outra pessoa.");
        }

        if (shift.EndCreatedAt == createdAt
            || (shift.EndCreatedAt is not null && await IsSentAsync(database, shift, request, cancellationToken)))
        {
            return (shift, false);
        }

        var before = new { shift.EndedAt };
        var endedAt = request.EndedAt.ToUniversalTime();
        Close(shift, endedAt, createdAt, origin, now);
        database.AddAudit(patientId, userId, "end", nameof(Shift), shift.Id, now, before, new { shift.EndedAt });
        // Com o relógio do aparelho adiantado, o "não feito" não pode ficar no futuro nem parecer retroativo.
        var usedEnd = RecordRules.NotAhead(endedAt, now);
        var launchedAt = RecordRules.IsClockOff(null, createdAt, now) ? usedEnd : createdAt;
        var closing = new HandoffClosing(
            userId, roles, usedEnd, endedAt, launchedAt, request.Handoff, origin);
        await HandoffRules.CloseAsync(database, patient, shift, closing, now, cancellationToken);
        await Notifier.ShiftLeftAsync(database, shift, now, cancellationToken);
        await database.SaveNewAsync("PK_Handoffs", cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return (shift, true);
    }

    /// <summary>O reenvio de um encerramento, reconhecido pelo id da passagem (contrato 10.1).</summary>
    private static Task<bool> IsSentAsync(
        ZelarDbContext database, Shift shift, EndShiftRequest request, CancellationToken cancellationToken)
    {
        var handoffId = request.Handoff?.Id;
        return database.Handoffs.AnyAsync(
            handoff => handoff.ShiftId == shift.Id && handoff.Id == handoffId, cancellationToken);
    }

    /// <summary>Começa o turno da escala que o horário atende ou, sem nenhum, um fora dela.</summary>
    private static async Task<Shift> OpenAsync(
        ZelarDbContext database, Guid userId, Role[] roles, Patient patient, StartShiftRequest request,
        RecordOrigin origin, DateTimeOffset now, CancellationToken cancellationToken)
    {
        await PatientAccess.RequireConsentAsync(database, patient.Id, cancellationToken);
        var (startedAt, createdAt) = (request.StartedAt.ToUniversalTime(), request.CreatedAt.ToUniversalTime());
        RecordRules.CheckTimes(startedAt, createdAt);
        RecordRules.CheckRetroactive(startedAt, createdAt, roles);
        startedAt = RecordRules.NotAhead(startedAt, now);

        var shift = await ScheduledAsync(database, userId, patient.Id, startedAt, cancellationToken);
        if (shift is null)
        {
            shift = NewUnscheduled(userId, patient, request.Id, startedAt, now);
            database.Add(shift);
        }
        else
        {
            shift.StartRequestId = request.Id;
            shift.ConfirmedAt ??= now;
        }

        shift.StartedAt = startedAt;
        await Notifier.ShiftsSettledAsync(database, [shift], now, cancellationToken);
        shift.StartCreatedAt = createdAt;
        shift.StartReceivedAt = now;
        shift.UpdatedAt = now;
        shift.CheckTime = RecordRules.IsClockOff(origin.DeviceTime, createdAt, now);
        database.AddAudit(
            patient.Id, userId, "start", nameof(Shift), shift.Id, now,
            after: new { shift.StartedAt, shift.Unscheduled });
        return shift;
    }

    /// <summary>O fim informado por uma pessoa; o que chega depois do encerramento automático ainda vale.</summary>
    private static void Close(
        Shift shift, DateTimeOffset endedAt, DateTimeOffset createdAt, RecordOrigin origin, DateTimeOffset now)
    {
        if (shift.StartedAt is not { } startedAt || shift.EndCreatedAt is not null)
        {
            throw new ApiError(409, "shift_not_active", "Este turno não está em andamento.");
        }

        RecordRules.CheckTimes(endedAt, createdAt);
        shift.CheckTime |= RecordRules.IsClockOff(origin.DeviceTime, createdAt, now);
        endedAt = RecordRules.NotAhead(endedAt, now);
        // Com o relógio do aparelho errado, o fim é aceito e marcado (contrato 10.3).
        if (endedAt < startedAt && !shift.CheckTime)
        {
            throw RecordRules.Invalid("O fim não pode ser antes do início.");
        }

        // Uma tela velha não transforma o turno já encerrado pelo sistema em um de vários dias.
        shift.EndedAt = shift.AutoClosed ? ShiftRules.WithinLimit(shift, endedAt) : endedAt > startedAt ? endedAt : startedAt;
        shift.EndCreatedAt = createdAt;
        shift.EndReceivedAt = now;
        shift.UpdatedAt = now;
    }

    private static ApiError AlreadyActive() =>
        new(409, "shift_already_active", "Você já está em um turno. Encerre-o antes de iniciar outro.");

    private static Task<Shift?> FindAsync(
        ZelarDbContext database, Guid patientId, Guid shiftId, CancellationToken cancellationToken) =>
        database.Shifts.FirstOrDefaultAsync(
            shift => shift.PatientId == patientId && (shift.Id == shiftId || shift.StartRequestId == shiftId),
            cancellationToken);

    private static async Task<Shift?> ExistingAsync(
        ZelarDbContext database, Guid userId, Guid patientId, Guid requestId, CancellationToken cancellationToken)
    {
        var existing = await database.Shifts.FirstOrDefaultAsync(
            shift => shift.StartedAt != null && (shift.Id == requestId || shift.StartRequestId == requestId),
            cancellationToken);
        return existing is null || (existing.PatientId == patientId && existing.UserId == userId)
            ? existing
            : throw ClientIds.InUse();
    }

    /// <summary>O turno da escala que este início atende: o de começo mais próximo.</summary>
    private static async Task<Shift?> ScheduledAsync(
        ZelarDbContext database, Guid userId, Guid patientId, DateTimeOffset startedAt,
        CancellationToken cancellationToken)
    {
        var earliest = startedAt + EarlyStart;
        var candidates = await database.Shifts
            .Where(shift => shift.PatientId == patientId && shift.UserId == userId && shift.CanceledAt == null
                && shift.StartedAt == null && shift.PlannedStart <= earliest && shift.PlannedEnd > startedAt)
            .ToListAsync(cancellationToken);
        return candidates.MinBy(shift => (shift.PlannedStart!.Value - startedAt).Duration());
    }

    private static Shift NewUnscheduled(
        Guid userId, Patient patient, Guid id, DateTimeOffset startedAt, DateTimeOffset now) => new()
        {
            Id = id,
            PatientId = patient.Id,
            UserId = userId,
            LocalDate = PatientTime.ToDate(startedAt, patient.TimeZone),
            Unscheduled = true,
            UpdatedAt = now,
        };

    /// <summary>Dois inícios ao mesmo tempo em pacientes diferentes só esbarram no índice.</summary>
    private static async Task SaveStartAsync(ZelarDbContext database, CancellationToken cancellationToken)
    {
        try
        {
            await database.SaveNewAsync("PK_Shifts", cancellationToken);
        }
        catch (DbUpdateException exception)
            when (exception.InnerException is PostgresException { ConstraintName: Shift.ActiveIndex })
        {
            throw AlreadyActive();
        }
    }
}
