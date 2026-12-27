using Microsoft.EntityFrameworkCore;
using Zelar.Api.Common;
using Zelar.Api.Data;
using Zelar.Api.Modules.Records;
using Zelar.Api.Modules.Shifts;

namespace Zelar.Api.Modules.Handoff;

/// <summary>Chamadas com o paciente travado e o turno da própria pessoa; quem chama grava.</summary>
public static class HandoffNoteRules
{
    private const int MaxTextLength = 1000;
    private const int MaxNotesPerShift = 20;

    /// <remarks>Grave antes de acrescentar outra, para o limite contar.</remarks>
    public static async Task<HandoffNote> AddAsync(
        ZelarDbContext database, Shift shift, string text, Guid id, DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        HandoffShift.RequireInProgress(shift);
        await PatientAccess.RequireConsentAsync(database, shift.PatientId, cancellationToken);
        text = text.Trim();
        if (text.Length == 0)
        {
            throw RecordRules.Invalid("Escreva a observação.");
        }

        RecordRules.CheckLength(text, MaxTextLength);
        var count = await database.HandoffNotes.CountAsync(
            note => note.ShiftId == shift.Id && note.DeletedAt == null, cancellationToken);
        if (count >= MaxNotesPerShift)
        {
            throw new ApiError(409, "note_limit", $"Cada turno aceita até {MaxNotesPerShift} observações.");
        }

        var note = new HandoffNote
        {
            Id = id,
            PatientId = shift.PatientId,
            ShiftId = shift.Id,
            AuthorUserId = shift.UserId,
            Text = text,
            CreatedAt = now,
        };
        database.Add(note);
        database.AddAudit(shift.PatientId, shift.UserId, "create", nameof(HandoffNote), id, now);
        return note;
    }

    /// <summary>Repetir não muda nada.</summary>
    public static void Delete(ZelarDbContext database, Shift shift, HandoffNote note, DateTimeOffset now)
    {
        if (note.DeletedAt is not null)
        {
            return;
        }

        HandoffShift.RequireInProgress(shift);
        note.DeletedAt = now;
        database.AddAudit(shift.PatientId, shift.UserId, "delete", nameof(HandoffNote), note.Id, now);
    }
}
