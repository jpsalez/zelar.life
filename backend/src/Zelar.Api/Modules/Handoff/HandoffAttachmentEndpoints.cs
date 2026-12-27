using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Zelar.Api.Common;
using Zelar.Api.Data;
using Zelar.Api.Modules.Auth;
using Zelar.Api.Modules.Records;

namespace Zelar.Api.Modules.Handoff;

public static class HandoffAttachmentEndpoints
{
    private const int MaxAudiosPerShift = 5;
    private const int MaxSeconds = 120;
    private const int MaxSizeMegabytes = 10;
    private const int MaxAudioBytes = MaxSizeMegabytes * 1024 * 1024;
    // O corpo leva também os cabeçalhos do multipart e os outros campos.
    private const int MaxBodyBytes = MaxAudioBytes + 64 * 1024;

    public static void MapHandoffAttachments(this IEndpointRouteBuilder api)
    {
        var patient = api.MapGroup("/patients/{patientId:guid}").Requires(Permission.View);
        patient.MapPut("/shifts/{shiftId:guid}/audios/{audioId:guid}", UploadAsync)
            .WithMetadata(new RequestSizeLimitAttribute(MaxBodyBytes))
            // A conta vem no cabeçalho, não em cookie.
            .DisableAntiforgery();
        patient.MapDelete("/shifts/{shiftId:guid}/audios/{audioId:guid}", DeleteAudioAsync);
        patient.MapDelete("/shifts/{shiftId:guid}/notes/{noteId:guid}", DeleteNoteAsync);
        patient.MapGet("/handoff-audios/{audioId:guid}", DownloadAsync);
    }

    private static async Task<IResult> UploadAsync(
        Guid patientId, Guid shiftId, Guid audioId, IFormFile audio, [FromForm] int seconds,
        [FromForm] DateTimeOffset createdAt, ClaimsPrincipal principal, ZelarDbContext database, IFileStore files,
        TimeProvider clock, CancellationToken cancellationToken)
    {
        if (audioId == Guid.Empty || seconds is < 1 or > MaxSeconds)
        {
            throw RecordRules.Invalid();
        }

        var userId = principal.UserId();
        var (contentType, content) = await ReadAsync(audio, cancellationToken);
        await using var transaction = await database.Database.BeginTransactionAsync(cancellationToken);
        await PatientAccess.LockAsync(database, userId, patientId, Permission.RecordCare, cancellationToken);
        var shift = await HandoffShift.OwnAsync(database, userId, patientId, shiftId, cancellationToken);
        var existing = await database.HandoffAudios.SingleOrDefaultAsync(
            entity => entity.Id == audioId, cancellationToken);
        if (existing is not null)
        {
            return (existing.ShiftId, existing.AuthorUserId) == (shift.Id, userId)
                ? Results.Ok(HandoffAudioResponse.From(existing))
                : throw ClientIds.InUse();
        }

        HandoffShift.RequireInProgress(shift);
        await CheckMayAddAsync(database, patientId, shift.Id, cancellationToken);
        var added = new HandoffAudio
        {
            Id = audioId,
            PatientId = patientId,
            ShiftId = shift.Id,
            AuthorUserId = userId,
            ContentType = contentType,
            SizeBytes = content.Length,
            Seconds = seconds,
            // O sufixo impede que um id repetido sobrescreva uma foto do paciente.
            StorageKey = $"{Photo.FolderOf(patientId)}/{audioId:N}.audio",
            CreatedAt = createdAt.ToUniversalTime(),
            ReceivedAt = clock.GetUtcNow(),
        };
        // A linha antes do arquivo, como nas fotos.
        database.Add(added);
        database.AddAudit(patientId, userId, "create", nameof(HandoffAudio), audioId, added.ReceivedAt);
        await database.SaveNewAsync("PK_HandoffAudios", cancellationToken);
        await files.SaveAsync(added.StorageKey, content, cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return Results.Json(HandoffAudioResponse.From(added), statusCode: StatusCodes.Status201Created);
    }

    private static async Task<(string ContentType, byte[] Content)> ReadAsync(
        IFormFile audio, CancellationToken cancellationToken)
    {
        if (audio.Length > MaxAudioBytes)
        {
            throw new ApiError(413, "payload_too_large", $"O áudio passa de {MaxSizeMegabytes} MB.");
        }

        using var buffer = new MemoryStream((int)audio.Length);
        await audio.CopyToAsync(buffer, cancellationToken);
        var content = buffer.ToArray();
        var contentType = AudioSignature.MimeTypeOf(content)
            ?? throw RecordRules.Invalid(AudioSignature.UnknownMessage);
        return (contentType, content);
    }

    private static async Task CheckMayAddAsync(
        ZelarDbContext database, Guid patientId, Guid shiftId, CancellationToken cancellationToken)
    {
        await PatientAccess.RequireConsentAsync(database, patientId, cancellationToken);
        var count = await database.HandoffAudios.CountAsync(
            audio => audio.ShiftId == shiftId && audio.DeletedAt == null, cancellationToken);
        if (count >= MaxAudiosPerShift)
        {
            throw new ApiError(409, "audio_limit", $"Cada turno aceita até {MaxAudiosPerShift} áudios.");
        }
    }

    /// <summary>O autor, e quem pode ver a passagem do turno.</summary>
    private static async Task<IResult> DownloadAsync(
        Guid patientId, Guid audioId, ClaimsPrincipal principal, ZelarDbContext database, IFileStore files,
        TimeProvider clock, HttpResponse response, CancellationToken cancellationToken)
    {
        var userId = principal.UserId();
        var audio = await database.HandoffAudios.AsNoTracking().SingleOrDefaultAsync(
            audio => audio.Id == audioId && audio.PatientId == patientId && audio.DeletedAt == null,
            cancellationToken) ?? throw ApiError.NotFound();
        if (audio.AuthorUserId != userId)
        {
            var visible = await HandoffQueries.VisibleAsync(
                database, userId, patientId, clock.GetUtcNow(), cancellationToken);
            if (!await visible.AnyAsync(handoff => handoff.ShiftId == audio.ShiftId, cancellationToken))
            {
                throw ApiError.NotFound();
            }
        }

        // Dado de saúde: não fica em cache, e o navegador não adivinha outro tipo.
        response.Headers.CacheControl = "private, no-store";
        response.Headers.XContentTypeOptions = "nosniff";
        // O Safari só toca áudio pedindo por partes (Range).
        return Results.Stream(files.OpenRead(audio.StorageKey), audio.ContentType, enableRangeProcessing: true);
    }

    private static async Task<IResult> DeleteAudioAsync(
        Guid patientId, Guid shiftId, Guid audioId, ClaimsPrincipal principal, ZelarDbContext database,
        IFileStore files, TimeProvider clock, CancellationToken cancellationToken)
    {
        var userId = principal.UserId();
        await using var transaction = await database.Database.BeginTransactionAsync(cancellationToken);
        await PatientAccess.LockAsync(database, userId, patientId, Permission.RecordCare, cancellationToken);
        var shift = await HandoffShift.OwnAsync(database, userId, patientId, shiftId, cancellationToken);
        var audio = await database.HandoffAudios.SingleOrDefaultAsync(
                audio => audio.Id == audioId && audio.ShiftId == shift.Id, cancellationToken)
            ?? throw ApiError.NotFound();
        if (audio.DeletedAt is null)
        {
            HandoffShift.RequireInProgress(shift);
            audio.DeletedAt = clock.GetUtcNow();
            database.AddAudit(patientId, userId, "delete", nameof(HandoffAudio), audioId, audio.DeletedAt.Value);
            await database.SaveChangesAsync(cancellationToken);
            // Antes do commit: se o arquivo não sair, a exclusão não vale e pode ser repetida.
            files.Delete(audio.StorageKey);
            await transaction.CommitAsync(cancellationToken);
        }

        return Results.NoContent();
    }

    private static async Task<IResult> DeleteNoteAsync(
        Guid patientId, Guid shiftId, Guid noteId, ClaimsPrincipal principal, ZelarDbContext database,
        TimeProvider clock, CancellationToken cancellationToken)
    {
        var userId = principal.UserId();
        await using var transaction = await database.Database.BeginTransactionAsync(cancellationToken);
        await PatientAccess.LockAsync(database, userId, patientId, Permission.RecordCare, cancellationToken);
        var shift = await HandoffShift.OwnAsync(database, userId, patientId, shiftId, cancellationToken);
        var note = await database.HandoffNotes.SingleOrDefaultAsync(
                note => note.Id == noteId && note.ShiftId == shift.Id, cancellationToken)
            ?? throw ApiError.NotFound();
        HandoffNoteRules.Delete(database, shift, note, clock.GetUtcNow());
        await database.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return Results.NoContent();
    }
}
