using System.Data;
using System.Security.Claims;
using Microsoft.AspNetCore.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Zelar.Api.Common;
using Zelar.Api.Data;
using Zelar.Api.Modules.Auth;
using Zelar.Api.Modules.Emergency;
using Zelar.Api.Modules.Handoff;
using Zelar.Api.Modules.Plan;
using Zelar.Api.Modules.Shifts;
using Zelar.Api.Modules.Shopping;

namespace Zelar.Api.Modules.Records;

/// <summary>Não usam o filtro de rota: quem foi removido ainda envia o que lançou antes (contrato 10.7).</summary>
public static class SyncEndpoints
{
    private const int MaxOutboxItems = 100;
    private const int FirstSyncDays = 7;
    private static readonly TimeSpan CursorSlack = TimeSpan.FromMinutes(1);

    public static void MapSync(this IEndpointRouteBuilder api)
    {
        api.MapPost("/sync/outbox", SendAsync);
        api.MapGet("/sync/changes", GetChangesAsync);
    }

    private static async Task<OutboxResponse> SendAsync(
        OutboxRequest request, ClaimsPrincipal principal, ZelarDbContext database, TimeProvider clock,
        IOptions<JsonOptions> json, ILogger<Outbox> logger, CancellationToken cancellationToken)
    {
        if (request.Items.Length > MaxOutboxItems || request.Items.Contains(null))
        {
            throw RecordRules.Invalid();
        }

        var outbox = new Outbox(
            database, principal.UserId(), request.SentAt, clock.GetUtcNow(), json.Value.SerializerOptions,
            logger);
        return new(await outbox.ApplyAsync(request.Items, cancellationToken));
    }

    private static async Task<SyncChanges> GetChangesAsync(
        Guid patientId, DateTimeOffset? cursor, ClaimsPrincipal principal, ZelarDbContext database,
        TimeProvider clock, CancellationToken cancellationToken)
    {
        // O plano e os registros precisam ser do mesmo momento.
        await using var transaction = await database.Database.BeginTransactionAsync(
            IsolationLevel.RepeatableRead, cancellationToken);
        var now = clock.GetUtcNow();
        var next = (now - CursorSlack).UtcDateTime;
        if (await PatientAccess.WasRemovedAsync(database, principal.UserId(), patientId, cancellationToken))
        {
            return new(next, AccessRemoved: true, [], [], [], [], [], null, null);
        }

        var patient = await database.Patients.SingleAsync(patient => patient.Id == patientId, cancellationToken);
        var records = await ChangedRecords(database, patient.Id, patient.TimeZone, cursor, now)
            .AsNoTracking()
            .Include(record => record.Edits)
            .OrderBy(record => record.At).ThenBy(record => record.Id)
            .ToListAsync(cancellationToken);
        var viewerId = principal.UserId();
        var context = await RecordQueries.ContextAsync(database, viewerId, records, cancellationToken);
        var photos = await ChangedPhotos(database, patient.Id, records, cursor)
            .VisibleTo(database, viewerId)
            .OrderBy(photo => photo.ReceivedAt).ThenBy(photo => photo.Id)
            .ToListAsync(cancellationToken);
        return new(
            next, AccessRemoved: false, [.. records.Select(record => CareRecordResponse.From(record, context))],
            [.. photos.Select(PhotoResponse.From)],
            await ShiftQueries.ChangedAsync(database, viewerId, patient, cursor, now, cancellationToken),
            await HandoffQueries.ChangedAsync(database, viewerId, patient.Id, cursor, now, cancellationToken),
            // A lista é curta e vem inteira: o que saiu dela some no aparelho.
            await ShoppingQueries.ListAsync(database, patient.Id, now, cancellationToken),
            await PlanQueries.CurrentAsync(database, patient, viewerId, now, cancellationToken),
            await EmergencyQueries.SheetAsync(database, patient, now, cancellationToken));
    }

    /// <summary>Sem cursor, as dos registros enviados; com ele, as enviadas ou apagadas desde então.</summary>
    private static IQueryable<Photo> ChangedPhotos(
        ZelarDbContext database, Guid patientId, List<CareRecord> records, DateTimeOffset? cursor)
    {
        var photos = database.Photos.Where(photo => photo.PatientId == patientId);
        if (cursor?.ToUniversalTime() is { } since)
        {
            return photos.Where(photo => photo.ReceivedAt >= since || photo.DeletedAt >= since);
        }

        var recordIds = records.Select(record => record.Id).ToList();
        return photos.Where(photo => recordIds.Contains(photo.RecordId));
    }

    /// <summary>Sem cursor, os de hoje e dos 7 dias anteriores; com ele, o que mudou desde então.</summary>
    private static IQueryable<CareRecord> ChangedRecords(
        ZelarDbContext database, Guid patientId, string timeZone, DateTimeOffset? cursor, DateTimeOffset now)
    {
        var records = database.CareRecords.Where(record => record.PatientId == patientId);
        if (cursor?.ToUniversalTime() is { } since)
        {
            return records.Where(record => record.UpdatedAt >= since);
        }

        var firstDay = PatientTime.ToDate(now, timeZone).AddDays(-FirstSyncDays);
        var start = PatientTime.ToInstant(firstDay, TimeOnly.MinValue, timeZone);
        return records.Where(record => record.ScheduledDate >= firstDay || record.At >= start);
    }
}
