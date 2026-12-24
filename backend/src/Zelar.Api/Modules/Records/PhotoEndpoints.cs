using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Zelar.Api.Common;
using Zelar.Api.Data;
using Zelar.Api.Modules.Auth;
using Zelar.Api.Modules.Team;

namespace Zelar.Api.Modules.Records;

public static class PhotoEndpoints
{
    private const int MaxPhotosPerRecord = 4;
    private const int MaxSizeBytes = 10 * 1024 * 1024;
    // O corpo leva também os cabeçalhos do multipart e o createdAt.
    private const int MaxBodyBytes = MaxSizeBytes + 64 * 1024;
    private static readonly TimeSpan UploaderWindow = TimeSpan.FromHours(24);

    public static void MapPhotos(this IEndpointRouteBuilder api)
    {
        var patient = api.MapGroup("/patients/{patientId:guid}").Requires(Permission.View);
        patient.MapPut("/records/{recordId:guid}/photos/{photoId:guid}", UploadAsync)
            .WithMetadata(new RequestSizeLimitAttribute(MaxBodyBytes))
            // A conta vem no cabeçalho, não em cookie.
            .DisableAntiforgery();
        patient.MapGet("/photos/{photoId:guid}", DownloadAsync);
        patient.MapDelete("/photos/{photoId:guid}", DeleteAsync);
    }

    private static async Task<IResult> UploadAsync(
        Guid patientId, Guid recordId, Guid photoId, IFormFile file, [FromForm] DateTimeOffset createdAt,
        ClaimsPrincipal principal, ZelarDbContext database, IFileStore files, TimeProvider clock,
        CancellationToken cancellationToken)
    {
        if (photoId == Guid.Empty)
        {
            throw RecordRules.Invalid();
        }

        var userId = principal.UserId();
        var (contentType, content) = await ReadImageAsync(file, cancellationToken);
        await using var transaction = await database.Database.BeginTransactionAsync(cancellationToken);
        await PatientAccess.LockAsync(database, userId, patientId, Permission.RecordCare, cancellationToken);
        await CheckMayAttachAsync(database, userId, patientId, recordId, cancellationToken);
        var existing = await database.Photos.SingleOrDefaultAsync(photo => photo.Id == photoId, cancellationToken);
        if (existing is not null)
        {
            return (existing.PatientId, existing.RecordId, existing.UploadedByUserId) == (patientId, recordId, userId)
                ? Results.Ok(PhotoResponse.From(existing))
                : throw ClientIds.InUse();
        }

        await CheckMayAddAsync(database, patientId, recordId, cancellationToken);
        var photo = new Photo
        {
            Id = photoId,
            PatientId = patientId,
            RecordId = recordId,
            UploadedByUserId = userId,
            ContentType = contentType,
            SizeBytes = content.Length,
            StorageKey = $"{Photo.FolderOf(patientId)}/{photoId:N}",
            CreatedAt = createdAt.ToUniversalTime(),
            ReceivedAt = clock.GetUtcNow(),
        };
        await StoreAsync(database, files, photo, content, cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return Results.Json(PhotoResponse.From(photo), statusCode: StatusCodes.Status201Created);
    }

    /// <summary>
    /// A linha antes do arquivo: um id recusado não grava nada em disco, e se o commit falhar o reenvio sobrescreve.
    /// </summary>
    private static async Task StoreAsync(
        ZelarDbContext database, IFileStore files, Photo photo, byte[] content, CancellationToken cancellationToken)
    {
        database.Add(photo);
        database.AddAudit(
            photo.PatientId, photo.UploadedByUserId, "create", nameof(Photo), photo.Id, photo.ReceivedAt);
        await database.SaveNewAsync("PK_Photos", cancellationToken);
        await files.SaveAsync(photo.StorageKey, content, cancellationToken);
    }

    /// <summary>O tipo vem do conteúdo, e o que se grava já vai sem metadados.</summary>
    private static async Task<(string ContentType, byte[] Content)> ReadImageAsync(
        IFormFile file, CancellationToken cancellationToken)
    {
        if (file.Length > MaxSizeBytes)
        {
            throw new ApiError(409, "photo_too_large", "A foto passa de 10 MB.");
        }

        using var buffer = new MemoryStream((int)file.Length);
        await file.CopyToAsync(buffer, cancellationToken);
        return ImageMetadata.Strip(buffer.ToArray())
            ?? throw new ApiError(409, "photo_type", "Envie uma imagem JPEG, PNG ou WebP.");
    }

    private static async Task CheckMayAttachAsync(
        ZelarDbContext database, Guid userId, Guid patientId, Guid recordId, CancellationToken cancellationToken)
    {
        var record = await RecordQueries.FindAsync(database, patientId, recordId, cancellationToken);
        if (record.DeletedAt is not null)
        {
            throw ApiError.NotFound();
        }

        var roles = await PatientAccess.RolesAsync(database, userId, patientId, cancellationToken);
        if (record.AuthorUserId != userId && !roles.Contains(Role.Responsible))
        {
            throw new ApiError(403, "forbidden", "Só quem registrou ou o responsável pode anexar foto.");
        }
    }

    private static async Task CheckMayAddAsync(
        ZelarDbContext database, Guid patientId, Guid recordId, CancellationToken cancellationToken)
    {
        await PatientAccess.RequirePhotosConsentAsync(database, patientId, cancellationToken);
        var count = await database.Photos.CountAsync(
            photo => photo.RecordId == recordId && photo.DeletedAt == null, cancellationToken);
        if (count >= MaxPhotosPerRecord)
        {
            throw new ApiError(409, "photo_limit", "Cada registro aceita até 4 fotos.");
        }
    }

    private static async Task<IResult> DownloadAsync(
        Guid patientId, Guid photoId, ClaimsPrincipal principal, ZelarDbContext database, IFileStore files,
        HttpResponse response, CancellationToken cancellationToken)
    {
        // Foto apagada ou de registro desfeito não é servida.
        var active = database.Photos.Where(photo => photo.Id == photoId && photo.PatientId == patientId
            && photo.DeletedAt == null
            && database.CareRecords.Any(record => record.Id == photo.RecordId && record.DeletedAt == null));
        if (await active.VisibleTo(database, principal.UserId()).SingleOrDefaultAsync(cancellationToken) is { } found)
        {
            // Dado de saúde: não fica em cache, e o navegador não adivinha outro tipo.
            response.Headers.CacheControl = "private, no-store";
            response.Headers.XContentTypeOptions = "nosniff";
            return Results.Stream(files.OpenRead(found.StorageKey), found.ContentType);
        }

        throw await active.AnyAsync(cancellationToken)
            ? new ApiError(403, "forbidden", "Você não tem permissão para ver esta foto.")
            : ApiError.NotFound();
    }

    private static async Task<IResult> DeleteAsync(
        Guid patientId, Guid photoId, ClaimsPrincipal principal, ZelarDbContext database, IFileStore files,
        TimeProvider clock, CancellationToken cancellationToken)
    {
        var userId = principal.UserId();
        await using var transaction = await database.Database.BeginTransactionAsync(cancellationToken);
        await PatientAccess.LockAsync(database, userId, patientId, Permission.RecordCare, cancellationToken);
        var photo = await database.Photos.SingleOrDefaultAsync(
                photo => photo.Id == photoId && photo.PatientId == patientId, cancellationToken)
            ?? throw ApiError.NotFound();
        var now = clock.GetUtcNow();
        await CheckMayDeleteAsync(database, userId, photo, now, cancellationToken);
        if (photo.DeletedAt is null)
        {
            photo.DeletedAt = now;
            database.AddAudit(patientId, userId, "delete", nameof(Photo), photo.Id, now);
            await database.SaveChangesAsync(cancellationToken);
            // Antes do commit: se o arquivo não sair, a exclusão não vale e pode ser repetida.
            files.Delete(photo.StorageKey);
            await transaction.CommitAsync(cancellationToken);
        }

        return Results.NoContent();
    }

    private static async Task CheckMayDeleteAsync(
        ZelarDbContext database, Guid userId, Photo photo, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var roles = await PatientAccess.RolesAsync(database, userId, photo.PatientId, cancellationToken);
        if (roles.Contains(Role.Responsible))
        {
            return;
        }

        if (photo.UploadedByUserId != userId)
        {
            throw new ApiError(403, "forbidden", "Só quem enviou ou o responsável pode apagar esta foto.");
        }

        if (now - photo.ReceivedAt > UploaderWindow)
        {
            throw new ApiError(
                409, "correction_window_closed", "Depois de 24 horas, só o responsável pode apagar a foto.");
        }
    }
}
