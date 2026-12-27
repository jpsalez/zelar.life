using Microsoft.EntityFrameworkCore;
using Zelar.Api.Common;
using Zelar.Api.Data;
using Zelar.Api.Modules.Inbox;
using Zelar.Api.Modules.Patients;
using Zelar.Api.Modules.Records;
using Zelar.Api.Modules.Team;

namespace Zelar.Api.Modules.Shifts;

/// <summary>O que o responsável faz na escala. Tudo trava o paciente.</summary>
public static class ScheduleWriter
{
    public static async Task<List<Shift>> CreateAsync(
        ZelarDbContext database, Guid actorId, Guid patientId, ShiftInput input, DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        ScheduleRules.Check(input);
        await using var transaction = await database.BeginOrJoinAsync(cancellationToken);
        var patient = await PatientAccess.LockAsync(
            database, actorId, patientId, Permission.Edit, cancellationToken);
        var isSingle = input.Repeat is NoRepeat;
        if (await database.WasCreatedAsync(
            patientId, actorId, isSingle ? nameof(Shift) : nameof(ShiftSeries), input.Id, cancellationToken))
        {
            return await database.Shifts
                .Where(shift => shift.PatientId == patientId
                    && (isSingle ? shift.Id == input.Id : shift.SeriesId == input.Id))
                .OrderBy(shift => shift.PlannedStart)
                .ToListAsync(cancellationToken);
        }

        var shifts = await AddAsync(database, actorId, patient, input, now, cancellationToken);
        // Gravado antes do aviso: o id repetido em outro paciente esbarra na chave do turno, não na do aviso.
        await database.SaveNewAsync(isSingle ? "PK_Shifts" : "PK_ShiftSeries", cancellationToken);
        await Notifier.ShiftScheduledAsync(
            database, shifts, InboxKind.ShiftAssigned, actorId, now, cancellationToken);
        await database.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return shifts;
    }

    /// <summary>Editar é cancelar o que existia e criar de novo, que volta a pedir confirmação.</summary>
    public static async Task<List<Shift>> ReplaceAsync(
        ZelarDbContext database, Guid actorId, Guid patientId, Guid shiftId, Scope scope, ShiftInput input,
        DateTimeOffset now, CancellationToken cancellationToken)
    {
        ScheduleRules.Check(input);
        await using var transaction = await database.BeginOrJoinAsync(cancellationToken);
        var patient = await PatientAccess.LockAsync(
            database, actorId, patientId, Permission.Edit, cancellationToken);
        var shift = await FindAsync(database, patientId, shiftId, cancellationToken);
        await CheckEditableAsync(database, shift, input.Version, now, cancellationToken);
        // Lidos antes do corte, que cancela os demais.
        var removedDays = shift.SeriesId is { } seriesId && scope == Scope.Following
            ? await CanceledDaysAsync(database, seriesId, shift.LocalDate, cancellationToken)
            : null;
        await CutAsync(database, shift, scope, CancelReason.Replaced, actorId, now, cancellationToken);
        // Grava antes, para o que saiu não contar como sobreposição.
        await database.SaveChangesAsync(cancellationToken);
        var shifts = await AddAsync(
            database, actorId, patient, ScheduleRules.ForScope(input, shift, scope) with { Id = null }, now,
            cancellationToken,
            removedDays);
        var kind = input.CaregiverId == shift.UserId ? InboxKind.ShiftChanged : InboxKind.ShiftAssigned;
        await Notifier.ShiftScheduledAsync(database, shifts, kind, actorId, now, cancellationToken);
        await database.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return shifts;
    }

    public static async Task DeleteAsync(
        ZelarDbContext database, Guid actorId, Guid patientId, Guid shiftId, Scope scope, DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        await using var transaction = await database.BeginOrJoinAsync(cancellationToken);
        await PatientAccess.LockAsync(database, actorId, patientId, Permission.Edit, cancellationToken);
        var shift = await FindAsync(database, patientId, shiftId, cancellationToken);
        if (ScheduleRules.IsLocked(shift, now))
        {
            throw ScheduleRules.Locked();
        }

        await CutAsync(database, shift, scope, CancelReason.Removed, actorId, now, cancellationToken);
        await database.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
    }

    /// <summary>Cancela o turno ou, nos seguintes de uma série, corta a série nele.</summary>
    public static async Task CutAsync(
        ZelarDbContext database, Shift shift, Scope scope, CancelReason reason, Guid actorId, DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        if (shift.SeriesId is not { } seriesId || scope == Scope.This)
        {
            ShiftRules.Cancel(database, shift, reason, actorId, now);
            await Notifier.ShiftsSettledAsync(database, [shift], now, cancellationToken);
            return;
        }

        var series = await database.ShiftSeries.SingleAsync(entity => entity.Id == seriesId, cancellationToken);
        series.CutBefore(shift.LocalDate);
        var following = await database.Shifts
            .Where(entity => entity.SeriesId == seriesId && entity.LocalDate >= shift.LocalDate
                && entity.StartedAt == null && entity.PlannedEnd > now)
            .ToListAsync(cancellationToken);
        following.ForEach(entity => ShiftRules.Cancel(database, entity, reason, actorId, now));
        await Notifier.ShiftsSettledAsync(database, following, now, cancellationToken);
    }

    private static async Task CheckEditableAsync(
        ZelarDbContext database, Shift shift, uint version, DateTimeOffset now, CancellationToken cancellationToken)
    {
        if (ScheduleRules.IsLocked(shift, now))
        {
            throw ScheduleRules.Locked();
        }

        if (shift.Version != version)
        {
            throw new ApiError(
                409, "conflict", "Alguém alterou isto antes de você. Atualize e tente de novo.",
                await ShiftQueries.ResponseAsync(database, shift, now, cancellationToken));
        }

        if (shift.CanceledAt is not null)
        {
            throw ScheduleRules.Locked();
        }
    }

    public static async Task<HashSet<DateOnly>> CanceledDaysAsync(
        ZelarDbContext database, Guid seriesId, DateOnly from, CancellationToken cancellationToken) =>
        [.. await database.Shifts
            .Where(shift => shift.SeriesId == seriesId && shift.LocalDate >= from && shift.CanceledAt != null)
            .Select(shift => shift.LocalDate)
            .ToListAsync(cancellationToken)];

    public static async Task<Shift> FindAsync(
        ZelarDbContext database, Guid patientId, Guid shiftId, CancellationToken cancellationToken) =>
        await database.Shifts.SingleOrDefaultAsync(
            shift => shift.PatientId == patientId && shift.Id == shiftId, cancellationToken)
        ?? throw ApiError.NotFound();

    /// <returns>Os papéis de quem vai ser escalado.</returns>
    public static async Task<Role[]> RequireMemberAsync(
        ZelarDbContext database, Guid patientId, Guid userId, CancellationToken cancellationToken) =>
        await database.Memberships
            .Where(member => member.PatientId == patientId && member.UserId == userId && member.RemovedAt == null)
            .Select(member => member.Roles)
            .SingleOrDefaultAsync(cancellationToken)
        ?? throw new ApiError(409, "not_a_caregiver", "Só quem está no cuidado pode ser escalado.");

    /// <summary>Cria o turno ou a série; quem chama trava o paciente e grava.</summary>
    /// <param name="removedDays">Só na troca de uma série: os dias que já tinham saído dela.</param>
    public static async Task<List<Shift>> AddAsync(
        ZelarDbContext database, Guid actorId, Patient patient, ShiftInput input, DateTimeOffset now,
        CancellationToken cancellationToken, IReadOnlySet<DateOnly>? removedDays = null)
    {
        await RequireMemberAsync(database, patient.Id, input.CaregiverId, cancellationToken);
        return input.Repeat is NoRepeat
            ? [await AddSingleAsync(database, actorId, patient, input, now, cancellationToken)]
            : await AddSeriesAsync(database, actorId, patient, input, now, removedDays, cancellationToken);
    }

    private static async Task<Shift> AddSingleAsync(
        ZelarDbContext database, Guid actorId, Patient patient, ShiftInput input, DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        var period = new TimeRange(input.Start.ToUniversalTime(), input.End.ToUniversalTime());
        if (period.End <= now)
        {
            throw RecordRules.Invalid("Escolha um horário que ainda não passou.");
        }

        var taken = await SeriesGenerator.TakenAsync(
            database, patient.Id, input.CaregiverId, now, cancellationToken);
        if (taken.Any(period.Overlaps))
        {
            throw ScheduleRules.Overlap();
        }

        var shift = new Shift
        {
            Id = ClientIds.OrNew(input.Id),
            PatientId = patient.Id,
            UserId = input.CaregiverId,
            LocalDate = PatientTime.ToDate(period.Start, patient.TimeZone),
            PlannedStart = period.Start,
            PlannedEnd = period.End,
            ConfirmedAt = input.CaregiverId == actorId ? now : null,
            Note = input.Note,
            AgreementOnFile = input.AgreementOnFile,
            UpdatedAt = now,
        };
        database.Add(shift);
        database.AddAudit(
            patient.Id, actorId, "create", nameof(Shift), shift.Id, now,
            after: new { shift.UserId, shift.PlannedStart, shift.PlannedEnd });
        return shift;
    }

    private static async Task<List<Shift>> AddSeriesAsync(
        ZelarDbContext database, Guid actorId, Patient patient, ShiftInput input, DateTimeOffset now,
        IReadOnlySet<DateOnly>? removedDays, CancellationToken cancellationToken)
    {
        var series = ShiftSeries.From(input, patient, actorId, now);
        database.Add(series);
        database.AddAudit(
            patient.Id, actorId, "create", nameof(ShiftSeries), series.Id, now,
            after: new { series.CaregiverUserId, series.FirstDate, series.StartTime, series.DurationMinutes });
        var (shifts, clashed) = await SeriesGenerator.GenerateAsync(
            database, series, patient, now, cancellationToken, removedDays);
        // Ao criar, a sobreposição recusa; na troca de uma série, o dia ocupado fica de fora, como no job.
        return clashed && removedDays is null ? throw ScheduleRules.Overlap() : shifts;
    }
}
