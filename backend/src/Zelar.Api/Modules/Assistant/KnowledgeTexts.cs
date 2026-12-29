using Microsoft.EntityFrameworkCore;
using Zelar.Api.Data;
using Zelar.Api.Modules.Handoff;
using Zelar.Api.Modules.Records;
using Zelar.Api.Modules.Reports;

namespace Zelar.Api.Modules.Assistant;

/// <summary>Um texto da base de conhecimento, com a origem.</summary>
public record KnowledgeText(
    KnowledgeSource Source, Guid Id, Guid PatientId, string Text, DateTimeOffset At, Guid AuthorId)
{
    public static KnowledgeText Of(PatientFact fact) =>
        new(KnowledgeSource.Fact, fact.Id, fact.PatientId, fact.Text, fact.CreatedAt, fact.AuthorUserId);

    public static KnowledgeText Of(CareRecord record)
    {
        var content = RecordText.Read(record) switch
        {
            IncidentData incident => RecordText.Incident(incident),
            MoodData { Mood: not Mood.Normal } mood when RecordMarks.IsTaken(record.Status) => RecordText.Mood(mood.Mood),
            BathData bath => bath.Skin,
            ExerciseData exercise => exercise.Reaction,
            _ => null,
        };
        string?[] parts = [RecordNames.Of(record), content, record.Reason, record.Note];
        return new(
            KnowledgeSource.Record, record.Id, record.PatientId,
            string.Join(" · ", parts.Where(part => !string.IsNullOrEmpty(part))), record.At, record.AuthorUserId);
    }

    public static KnowledgeText Of(Handoff.Handoff handoff) =>
        new(KnowledgeSource.Handoff, handoff.Id, handoff.PatientId, handoff.Note!, handoff.SentAt, handoff.FromUserId);

    public static KnowledgeText Of(HandoffNote note) =>
        new(KnowledgeSource.HandoffNote, note.Id, note.PatientId, note.Text, note.CreatedAt, note.AuthorUserId);
}

/// <summary>O que entra na base de conhecimento. Relatos e conversas nunca entram.</summary>
public static class KnowledgeTexts
{
    public static IQueryable<PatientFact> Facts(ZelarDbContext database) =>
        database.PatientFacts.Where(fact => fact.DeletedAt == null && fact.ReplacedById == null);

    /// <summary>Só os que contam algo além de "feito": o resto se responde melhor pela consulta exata.</summary>
    public static IQueryable<CareRecord> Records(ZelarDbContext database) =>
        database.CareRecords.Where(record => record.DeletedAt == null
            && (record.Note != null || record.Reason != null || record.Type == RecordType.Incident
                || (record.Type == RecordType.Mood
                    && !EF.Functions.JsonContains(record.Data, """{"mood": "normal"}"""))
                || EF.Functions.JsonExists(record.Data, "skin")
                || EF.Functions.JsonExists(record.Data, "reaction")));

    public static IQueryable<Handoff.Handoff> Handoffs(ZelarDbContext database) =>
        database.Handoffs.Where(handoff => handoff.Note != null);

    public static IQueryable<HandoffNote> Notes(ZelarDbContext database) =>
        database.HandoffNotes.Where(note => note.DeletedAt == null);
}
