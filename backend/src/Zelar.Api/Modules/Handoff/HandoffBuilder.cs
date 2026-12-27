using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Zelar.Api.Common;
using Zelar.Api.Data;
using Zelar.Api.Modules.Patients;
using Zelar.Api.Modules.Plan;
using Zelar.Api.Modules.Records;
using Zelar.Api.Modules.Shifts;

namespace Zelar.Api.Modules.Handoff;

/// <summary>O que o servidor calcula de um turno que termina em <c>End</c>.</summary>
public record HandoffContent(
    DateTimeOffset End, Guid? ToUserId, SummaryFacts Facts, PendingItem[] Pending, UpcomingItem[] Upcoming,
    IReadOnlyList<PlanItem> Items);

public static class HandoffBuilder
{
    private static readonly TimeSpan CarryLimit = TimeSpan.FromHours(24);
    private static readonly TimeSpan UpcomingWindow = TimeSpan.FromHours(12);
    private static readonly TimeSpan NextShiftEarliest = TimeSpan.FromHours(1);
    private static readonly TimeSpan NextShiftLatest = TimeSpan.FromHours(24);

    /// <param name="factsEnd">Até quando um registro do turno entra no resumo.</param>
    public static async Task<HandoffContent> BuildAsync(
        ZelarDbContext database, Patient patient, Shift shift, DateTimeOffset end, DateTimeOffset factsEnd,
        DateTimeOffset now, CancellationToken cancellationToken)
    {
        var start = PatientTime.ToMinute(shift.StartedAt!.Value);
        var deliveredUntil = await DeliveredUntilAsync(database, shift, start, cancellationToken);
        var items = await PlanQueries.ItemsAsync(database, patient.Id, cancellationToken);
        var planned = DayTasks.Doses(items, start, end, patient.TimeZone).ToList();
        var carried = await CarriedAsync(database, shift, end, items, cancellationToken);
        var candidates = carried
            .Concat(planned.Select(dose => new PendingItem(dose.TaskId, dose.Title, dose.At, PendingKind.Task)))
            .DistinctBy(pending => pending.Id)
            .ToList();
        var questions = await QuestionsAsync(database, patient.Id, end, cancellationToken);
        var records = await RecordsAsync(database, patient, start, factsEnd, candidates, cancellationToken);
        var recorded = records
            .Where(record => record is { PlanItemId: not null, ScheduledTime: not null })
            .ToLookup(record => CareRecordResponse.TaskIdOf(
                record.PlanItemId!.Value, record.ScheduledDate!.Value, record.ScheduledTime));
        var facts = new SummaryFacts(
            [.. records.Where(record => record.At >= start && record.At <= factsEnd
                && !(record.CreatedAt <= deliveredUntil))],
            planned.Count(dose => recorded[dose.TaskId].Any(record => record.Status == RecordStatus.Done)),
            planned.Count, VitalsRules.Ranges(items, now), patient.TimeZone);
        return new(
            end, await NextCaregiverAsync(database, shift, end, cancellationToken), facts,
            [.. candidates.Where(pending => !recorded.Contains(pending.Id)).Concat(questions)
                .OrderBy(pending => pending.DueAt)],
            Upcoming(items, end, patient.TimeZone), items);
    }

    /// <summary>
    /// Na troca dentro do mesmo minuto, o fim do turno anterior: o que foi lançado até ali já está no resumo dele.
    /// </summary>
    private static Task<DateTimeOffset?> DeliveredUntilAsync(
        ZelarDbContext database, Shift shift, DateTimeOffset start, CancellationToken cancellationToken) =>
        database.Shifts
            .Where(other => other.PatientId == shift.PatientId && other.Id != shift.Id
                && other.EndedAt >= start && other.EndedAt <= shift.StartedAt)
            .MaxAsync(other => other.EndedAt, cancellationToken);

    /// <summary>
    /// O que a passagem anterior passou adiante, menos o que tem mais de 24 horas e o de item suspenso ou excluído.
    /// </summary>
    private static async Task<IEnumerable<PendingItem>> CarriedAsync(
        ZelarDbContext database, Shift shift, DateTimeOffset end, IReadOnlyCollection<PlanItem> items,
        CancellationToken cancellationToken)
    {
        var previous = await database.Handoffs.AsNoTracking()
            .Where(handoff => handoff.PatientId == shift.PatientId && handoff.ShiftId != shift.Id
                && handoff.SentAt <= end)
            .OrderByDescending(handoff => handoff.SentAt)
            .FirstOrDefaultAsync(cancellationToken);
        var stopped = items
            .Where(item => item.DeletedAt is not null
                || PlanRules.InForce(item.Versions, end) is { Status: PlanItemStatus.Suspended })
            .Select(item => item.Id)
            .ToHashSet();
        // As dúvidas não são carregadas: a cada passagem valem as que continuam sem resposta.
        return (previous?.Pending ?? [])
            .Where(pending => pending.Kind == PendingKind.Task && pending.Decision?.Decision != Decision.WontDo
                && end - pending.DueAt <= CarryLimit
                && !stopped.Contains(RecordRules.ParseTaskId(pending.Id).ItemId))
            .Select(pending => pending with { Decision = null });
    }

    /// <summary>Sem o texto, que só o autor e o responsável leem.</summary>
    private static async Task<List<PendingItem>> QuestionsAsync(
        ZelarDbContext database, Guid patientId, DateTimeOffset end, CancellationToken cancellationToken) =>
        [.. (await database.Questions.AsNoTracking()
            .Where(question => question.PatientId == patientId && question.CreatedAt <= end
                && question.AnsweredAt == null)
            .ToListAsync(cancellationToken))
            .Select(question => new PendingItem(
                question.Id.ToString(), "Dúvida sem resposta", question.CreatedAt, PendingKind.Question))];

    /// <summary>Os ativos do turno e os das doses que podem estar pendentes.</summary>
    private static Task<List<CareRecord>> RecordsAsync(
        ZelarDbContext database, Patient patient, DateTimeOffset start, DateTimeOffset end,
        IEnumerable<PendingItem> candidates, CancellationToken cancellationToken)
    {
        var firstDay = PatientTime.ToDate(
            candidates.Select(pending => pending.DueAt).Append(start).Min(), patient.TimeZone);
        var lastDay = PatientTime.ToDate(end, patient.TimeZone);
        return database.CareRecords.AsNoTracking()
            .Where(record => record.PatientId == patient.Id && record.DeletedAt == null
                && ((record.ScheduledDate >= firstDay && record.ScheduledDate <= lastDay)
                    || (record.At >= start && record.At <= end)))
            .OrderBy(record => record.At).ThenBy(record => record.Id)
            .ToListAsync(cancellationToken);
    }

    private static async Task<Guid?> NextCaregiverAsync(
        ZelarDbContext database, Shift shift, DateTimeOffset end, CancellationToken cancellationToken)
    {
        var (earliest, latest) = (end - NextShiftEarliest, end + NextShiftLatest);
        var next = await database.Shifts
            .Where(other => other.PatientId == shift.PatientId && other.Id != shift.Id && other.CanceledAt == null
                && (other.EndedAt == null || other.EndedAt > end)
                && (other.PlannedStart ?? other.StartedAt) >= earliest
                && (other.PlannedStart ?? other.StartedAt) <= latest)
            .OrderBy(other => other.PlannedStart ?? other.StartedAt)
            .ToListAsync(cancellationToken);
        // Quem perde o acesso tem os turnos cancelados na mesma transação, ainda não gravada.
        return next.FirstOrDefault(other => other.CanceledAt == null)?.UserId;
    }

    private static UpcomingItem[] Upcoming(IReadOnlyCollection<PlanItem> items, DateTimeOffset end, string timeZone)
    {
        var zone = TimeZoneInfo.FindSystemTimeZoneById(timeZone);
        return
        [
            .. DayTasks.Doses(items, end.AddTicks(1), end + UpcomingWindow, timeZone)
                .Select(dose => new UpcomingItem(
                    TimeZoneInfo.ConvertTime(dose.At, zone).ToString("HH:mm", CultureInfo.InvariantCulture),
                    dose.Title)),
        ];
    }
}
