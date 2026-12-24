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
        ZelarDbContext database, CareRecord record, CancellationToken cancellationToken) =>
        CareRecordResponse.From(record, await UserNamesAsync(database, [record], cancellationToken));

    /// <summary>De quem fez, corrigiu e desfez; quem perdeu o acesso continua com o nome.</summary>
    public static Task<Dictionary<Guid, string>> UserNamesAsync(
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
        ZelarDbContext database, Guid patientId, CancellationToken cancellationToken)
    {
        var records = await database.CareRecords
            .Include(record => record.Edits)
            .Where(record => record.PatientId == patientId)
            .OrderBy(record => record.At).ThenBy(record => record.Id)
            .ToListAsync(cancellationToken);
        var names = await UserNamesAsync(database, records, cancellationToken);
        return
        [
            .. records.Select(record => new ExportedCareRecord(
                CareRecordResponse.From(record, names), record.Title, record.Type,
                record.IsDuplicate, record.DeletedByUserId is { } userId ? names[userId] : null)),
        ];
    }
}
