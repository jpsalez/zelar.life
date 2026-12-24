using Microsoft.EntityFrameworkCore;
using Zelar.Api.Common;
using Zelar.Api.Data;

namespace Zelar.Api.Modules.Records;

public static class RecordQueries
{
    public static async Task<CareRecord> FindAsync(
        ZelarDbContext database, Guid patientId, Guid recordId, CancellationToken cancellationToken) =>
        await database.CareRecords
            .Include(record => record.Edits)
            .SingleOrDefaultAsync(
                record => record.Id == recordId && record.PatientId == patientId, cancellationToken)
        ?? throw ApiError.NotFound();

    public static async Task<CareRecordResponse> ResponseAsync(
        ZelarDbContext database, Guid viewerId, CareRecord record, CancellationToken cancellationToken) =>
        CareRecordResponse.From(record, await ContextAsync(database, viewerId, [record], cancellationToken));

    public static async Task<RecordContext> ContextAsync(
        ZelarDbContext database, Guid viewerId, IReadOnlyCollection<CareRecord> records,
        CancellationToken cancellationToken)
    {
        var recordIds = records.Select(record => record.Id).ToList();
        var photos = await database.Photos
            .Where(photo => recordIds.Contains(photo.RecordId) && photo.DeletedAt == null)
            .VisibleTo(database, viewerId)
            .OrderBy(photo => photo.ReceivedAt).ThenBy(photo => photo.Id)
            .Select(photo => new { photo.RecordId, photo.Id })
            .ToListAsync(cancellationToken);
        return new(
            await UserNamesAsync(database, records, cancellationToken),
            photos.ToLookup(photo => photo.RecordId, photo => photo.Id));
    }

    /// <summary>De quem fez, corrigiu e desfez; quem perdeu o acesso continua com o nome.</summary>
    private static Task<Dictionary<Guid, string>> UserNamesAsync(
        ZelarDbContext database, IEnumerable<CareRecord> records, CancellationToken cancellationToken)
    {
        var ids = records
            .SelectMany(record => record.Edits
                .Select(edit => edit.UserId)
                .Append(record.AuthorUserId)
                .Append(record.DeletedByUserId ?? record.AuthorUserId))
            .Distinct()
            .ToList();
        return database.Users
            .Where(user => ids.Contains(user.Id))
            .ToDictionaryAsync(user => user.Id, user => user.Name, cancellationToken);
    }

    /// <summary>Todos, inclusive os desfeitos.</summary>
    public static async Task<ExportedCareRecord[]> ExportAsync(
        ZelarDbContext database, Guid viewerId, Guid patientId, CancellationToken cancellationToken)
    {
        var records = await database.CareRecords
            .Include(record => record.Edits)
            .Where(record => record.PatientId == patientId)
            .OrderBy(record => record.At).ThenBy(record => record.Id)
            .ToListAsync(cancellationToken);
        var context = await ContextAsync(database, viewerId, records, cancellationToken);
        return
        [
            .. records.Select(record => new ExportedCareRecord(
                CareRecordResponse.From(record, context), record.Title, record.Type,
                record.IsDuplicate, record.DeletedByUserId is { } userId ? context.Names[userId] : null)),
        ];
    }

    /// <summary>Só os dados, inclusive das apagadas; os arquivos não vão junto.</summary>
    public static Task<ExportedPhoto[]> ExportPhotosAsync(
        ZelarDbContext database, Guid patientId, CancellationToken cancellationToken) =>
        (from photo in database.Photos
         where photo.PatientId == patientId
         join user in database.Users on photo.UploadedByUserId equals user.Id
         orderby photo.ReceivedAt, photo.Id
         select new ExportedPhoto(PhotoResponse.From(photo), user.Name))
        .ToArrayAsync(cancellationToken);
}
