using Microsoft.EntityFrameworkCore;
using Zelar.Api.Common;
using Zelar.Api.Data;
using Zelar.Api.Modules.Team;

namespace Zelar.Api.Modules.Records;

public static class PhotoRules
{
    /// <summary>Responsável e cuidador veem todas; o familiar, só as que enviou (contrato 3.9).</summary>
    public static IQueryable<Photo> VisibleTo(this IQueryable<Photo> photos, ZelarDbContext database, Guid userId) =>
        photos.Where(photo => photo.UploadedByUserId == userId || database.Memberships.Any(
            membership => membership.PatientId == photo.PatientId && membership.UserId == userId
                && membership.RemovedAt == null
                && (membership.Roles.Contains(Role.Responsible) || membership.Roles.Contains(Role.Caregiver))));

    /// <summary>O tipo vem do conteúdo, e o que se grava ou se envia à IA já vai sem metadados.</summary>
    public static async Task<(string ContentType, byte[] Content)> ReadImageAsync(
        IFormFile file, int maxMegabytes, CancellationToken cancellationToken)
    {
        if (file.Length > maxMegabytes * 1024 * 1024)
        {
            throw new ApiError(409, "photo_too_large", $"A foto passa de {maxMegabytes} MB.");
        }

        using var buffer = new MemoryStream((int)file.Length);
        await file.CopyToAsync(buffer, cancellationToken);
        return ImageMetadata.Strip(buffer.ToArray()) ?? throw InvalidType();
    }

    public static ApiError InvalidType() => new(409, "photo_type", "Envie uma imagem JPEG, PNG ou WebP.");

    /// <summary>Quando o consentimento de fotos é desmarcado. Quem chama já travou o paciente.</summary>
    public static async Task DeleteAllAsync(
        ZelarDbContext database, IFileStore files, Guid patientId, DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        var photos = await database.Photos
            .Where(photo => photo.PatientId == patientId && photo.DeletedAt == null)
            .ToListAsync(cancellationToken);
        foreach (var photo in photos)
        {
            photo.DeletedAt = now;
        }

        await database.SaveChangesAsync(cancellationToken);
        photos.ForEach(photo => files.Delete(photo.StorageKey));
    }
}
