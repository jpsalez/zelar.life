using System.Data;
using Microsoft.EntityFrameworkCore;
using Zelar.Api.Common;
using Zelar.Api.Data;
using Zelar.Api.Modules.Plan;
using Zelar.Api.Modules.Shifts;
using Zelar.Api.Modules.Team;

namespace Zelar.Api.Modules.Handoff;

public static class HandoffQueries
{
    private const int PageSize = 20;
    private const int FirstSyncDays = 7;

    public static Task<Handoff?> LatestAsync(
        ZelarDbContext database, Guid patientId, CancellationToken cancellationToken) =>
        database.Handoffs.AsNoTracking()
            .Where(handoff => handoff.PatientId == patientId)
            .OrderByDescending(handoff => handoff.SentAt).ThenByDescending(handoff => handoff.Id)
            .FirstOrDefaultAsync(cancellationToken);

    /// <summary>
    /// O responsável vê todas; os demais, as que entregaram, as que leram e, em turno, a que há para receber.
    /// </summary>
    public static async Task<IQueryable<Handoff>> VisibleAsync(
        ZelarDbContext database, Guid viewerId, Guid patientId, DateTimeOffset now,
        CancellationToken cancellationToken) =>
        await VisibleAsync(
            database, viewerId, patientId,
            await ToReceiveIdAsync(database, viewerId, patientId, now, cancellationToken), cancellationToken);

    private static async Task<IQueryable<Handoff>> VisibleAsync(
        ZelarDbContext database, Guid viewerId, Guid patientId, Guid? toReceive,
        CancellationToken cancellationToken)
    {
        var handoffs = database.Handoffs.AsNoTracking().Where(handoff => handoff.PatientId == patientId);
        var roles = await PatientAccess.RolesAsync(database, viewerId, patientId, cancellationToken);
        return roles.Contains(Role.Responsible)
            ? handoffs
            : handoffs.Where(handoff => handoff.FromUserId == viewerId || handoff.Id == toReceive
                || database.HandoffAcks.Any(ack => ack.HandoffId == handoff.Id && ack.UserId == viewerId));
    }

    /// <summary>Só há passagem para receber para quem está em turno.</summary>
    private static async Task<Guid?> ToReceiveIdAsync(
        ZelarDbContext database, Guid viewerId, Guid patientId, DateTimeOffset now,
        CancellationToken cancellationToken) =>
        await ShiftRules.IsOnShiftAsync(database, viewerId, patientId, now, cancellationToken)
            ? (await LatestAsync(database, patientId, cancellationToken))?.Id
            : null;

    /// <summary>Do mais novo para o mais antigo; o cursor é o id da última linha recebida.</summary>
    public static async Task<HandoffPage> PageAsync(
        ZelarDbContext database, Guid viewerId, Guid patientId, Guid? cursor, DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        var handoffs = await VisibleAsync(database, viewerId, patientId, now, cancellationToken);
        if (cursor is not null)
        {
            var last = await handoffs.SingleOrDefaultAsync(handoff => handoff.Id == cursor, cancellationToken)
                ?? throw new ApiError(400, "validation", "Confira os dados enviados.");
            handoffs = handoffs.Where(handoff => EF.Functions.LessThan(
                ValueTuple.Create(handoff.SentAt, handoff.Id), ValueTuple.Create(last.SentAt, last.Id)));
        }

        var page = await handoffs
            .OrderByDescending(handoff => handoff.SentAt).ThenByDescending(handoff => handoff.Id)
            .Take(PageSize + 1)
            .ToListAsync(cancellationToken);
        var items = await ResponsesAsync(
            database, viewerId, patientId, [.. page.Take(PageSize)], now, cancellationToken);
        return new(items, page.Count > PageSize ? items[^1].Id : null);
    }

    /// <summary>
    /// Sem cursor, as dos últimos 7 dias; com ele, as recebidas ou lidas desde então. Em turno, sempre a que há
    /// para receber, que o aparelho pode não ter podido ver antes.
    /// </summary>
    public static async Task<HandoffResponse[]> ChangedAsync(
        ZelarDbContext database, Guid viewerId, Guid patientId, DateTimeOffset? cursor, DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        var toReceive = await ToReceiveIdAsync(database, viewerId, patientId, now, cancellationToken);
        var visible = await VisibleAsync(database, viewerId, patientId, toReceive, cancellationToken);
        if (cursor?.ToUniversalTime() is { } since)
        {
            visible = visible.Where(handoff => handoff.Id == toReceive || handoff.ReceivedAt >= since
                || database.HandoffAcks.Any(ack =>
                    ack.HandoffId == handoff.Id && ack.UserId == viewerId && ack.ReceivedAt >= since));
        }
        else
        {
            var first = now.AddDays(-FirstSyncDays);
            visible = visible.Where(handoff => handoff.Id == toReceive || handoff.SentAt >= first);
        }

        var handoffs = await visible.OrderBy(handoff => handoff.SentAt).ToListAsync(cancellationToken);
        return await ResponsesAsync(database, viewerId, patientId, handoffs, now, cancellationToken);
    }

    public static async Task<HandoffResponse> ResponseAsync(
        ZelarDbContext database, Guid viewerId, Handoff handoff, DateTimeOffset now,
        CancellationToken cancellationToken) =>
        (await ResponsesAsync(database, viewerId, handoff.PatientId, [handoff], now, cancellationToken))[0];

    /// <returns>Nula nos turnos encerrados antes de existir a passagem.</returns>
    public static async Task<HandoffResponse?> ForShiftAsync(
        ZelarDbContext database, Guid viewerId, Guid shiftId, DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        var handoff = await database.Handoffs.AsNoTracking()
            .SingleOrDefaultAsync(handoff => handoff.ShiftId == shiftId, cancellationToken);
        return handoff is null
            ? null
            : await ResponseAsync(database, viewerId, handoff, now, cancellationToken);
    }

    /// <summary>A passagem como ficaria se o turno terminasse agora; nada é gravado.</summary>
    public static async Task<HandoffResponse> DraftAsync(
        ZelarDbContext database, Guid userId, Guid patientId, DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        await using var transaction = await database.Database.BeginTransactionAsync(
            IsolationLevel.RepeatableRead, cancellationToken);
        var shift = await database.Shifts.Active().SingleOrDefaultAsync(
            shift => shift.PatientId == patientId && shift.UserId == userId, cancellationToken)
            ?? throw new ApiError(409, "shift_not_active", "Você não está em um turno.");
        var patient = await database.Patients.SingleAsync(patient => patient.Id == patientId, cancellationToken);
        var content = await HandoffBuilder.BuildAsync(
            database, patient, shift, end: now, factsEnd: now, now, cancellationToken);
        var summary = HandoffSummary.Write(content.Facts, []);
        var draft = new Handoff
        {
            Id = Guid.Empty,
            PatientId = patientId,
            ShiftId = shift.Id,
            FromUserId = userId,
            ShiftStart = shift.StartedAt!.Value,
            ShiftEnd = now,
            ToUserId = content.ToUserId,
            OriginalSummary = summary,
            Summary = summary,
            Pending = content.Pending,
            Upcoming = content.Upcoming,
        };
        return await ResponseAsync(database, userId, draft, now, cancellationToken);
    }

    private static async Task<HandoffResponse[]> ResponsesAsync(
        ZelarDbContext database, Guid viewerId, Guid patientId, IReadOnlyCollection<Handoff> handoffs,
        DateTimeOffset now, CancellationToken cancellationToken)
    {
        if (handoffs.Count == 0)
        {
            return [];
        }

        var roles = await PatientAccess.RolesAsync(database, viewerId, patientId, cancellationToken);
        var names = await NamesAsync(database, handoffs, cancellationToken);
        var ids = handoffs.Select(handoff => handoff.Id).ToList();
        var reads = await database.HandoffAcks
            .Where(ack => ids.Contains(ack.HandoffId) && ack.UserId == viewerId)
            .ToDictionaryAsync(ack => ack.HandoffId, ack => ack.ReadAt, cancellationToken);
        var changes = await PlanChanges.ForReaderAsync(database, viewerId, patientId, now, cancellationToken);
        var shiftIds = handoffs.Select(handoff => handoff.ShiftId).ToList();
        var audios = (await database.HandoffAudios.AsNoTracking()
            .Where(audio => shiftIds.Contains(audio.ShiftId) && audio.DeletedAt == null)
            .OrderBy(audio => audio.CreatedAt).ThenBy(audio => audio.Id)
            .ToListAsync(cancellationToken))
            .ToLookup(audio => audio.ShiftId, HandoffAudioResponse.From);
        var notes = (await database.HandoffNotes.AsNoTracking()
            .Where(note => shiftIds.Contains(note.ShiftId) && note.DeletedAt == null)
            .OrderBy(note => note.CreatedAt).ThenBy(note => note.Id)
            .ToListAsync(cancellationToken))
            .ToLookup(note => note.ShiftId, note => new HandoffNoteResponse(note.Id, note.Text, note.CreatedAt));
        var latestId = (await LatestAsync(database, patientId, cancellationToken))?.Id;
        return
        [
            .. handoffs.Select(handoff => new HandoffResponse(
                handoff.Id, handoff.PatientId, names[handoff.FromUserId], Name(handoff.ToUserId), handoff.ShiftStart,
                handoff.ShiftEnd, handoff.Summary,
                roles.Contains(Role.Responsible) ? handoff.OriginalSummary : null,
                Name(handoff.SummaryEditedByUserId), handoff.Note, [.. audios[handoff.ShiftId]],
                [.. notes[handoff.ShiftId]], handoff.Pending, ChangesOf(handoff),
                handoff.Upcoming, reads.TryGetValue(handoff.Id, out var readAt) ? readAt : null,
                Name(handoff.ClosedByUserId), handoff.ClosedBySystem)),
        ];

        string? Name(Guid? userId) => userId is { } id ? names[id] : null;

        // A que há para receber e o rascunho mostram o que é novo para quem lê; as antigas, o que mudou no turno.
        PlanChange[] ChangesOf(Handoff handoff) => handoff.Id == latestId || handoff.Id == Guid.Empty
            ? changes.Since(handoff.ShiftStart)
            : changes.Between(handoff.ShiftStart, handoff.ShiftEnd);
    }

    /// <summary>Só o primeiro nome, como na escala.</summary>
    private static async Task<Dictionary<Guid, string>> NamesAsync(
        ZelarDbContext database, IEnumerable<Handoff> handoffs, CancellationToken cancellationToken)
    {
        var ids = handoffs
            .SelectMany(handoff => new[]
            {
                handoff.FromUserId, handoff.ToUserId, handoff.SummaryEditedByUserId, handoff.ClosedByUserId,
            })
            .OfType<Guid>()
            .Distinct()
            .ToList();
        var users = await database.Users.Where(user => ids.Contains(user.Id)).ToListAsync(cancellationToken);
        return users.ToDictionary(user => user.Id, user => ShiftCaregiver.From(user.Id, user.Name).Name);
    }

    /// <summary>Todas, com quem leu; as mudanças do plano já vão na exportação do plano.</summary>
    public static async Task<ExportedHandoff[]> ExportAsync(
        ZelarDbContext database, Guid viewerId, Guid patientId, DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        var handoffs = await database.Handoffs.AsNoTracking()
            .Where(handoff => handoff.PatientId == patientId)
            .OrderBy(handoff => handoff.SentAt).ThenBy(handoff => handoff.Id)
            .ToListAsync(cancellationToken);
        var responses = await ResponsesAsync(database, viewerId, patientId, handoffs, now, cancellationToken);
        var reads = (await (
            from ack in database.HandoffAcks
            join handoff in database.Handoffs on ack.HandoffId equals handoff.Id
            where handoff.PatientId == patientId
            join user in database.Users on ack.UserId equals user.Id
            orderby ack.ReadAt
            select new { ack.HandoffId, user.Name, ack.ReadAt })
            .ToListAsync(cancellationToken))
            .ToLookup(read => read.HandoffId, read => new ExportedHandoffRead(read.Name, read.ReadAt));
        return
        [
            .. responses.Select(response => new ExportedHandoff(
                response with { PlanChanges = [] }, [.. reads[response.Id]])),
        ];
    }
}
