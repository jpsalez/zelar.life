using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Zelar.Api.Common;
using Zelar.Api.Data;
using Zelar.Api.Modules.Patients;
using Zelar.Api.Modules.Plan;
using Zelar.Api.Modules.Records;
using Zelar.Api.Modules.Shifts;

namespace Zelar.Api.Modules.Handoff;

/// <summary>
/// Chamado por quem encerra um turno, na própria transação e com o paciente travado; quem chama grava.
/// </summary>
public static class HandoffRules
{
    private const int MaxNoteLength = 2000;
    private const int MaxSummaryLength = 10_000;

    /// <summary>Depois do encerramento automático, o fim informado por uma pessoa completa a passagem.</summary>
    public static async Task CloseAsync(
        ZelarDbContext database, Patient patient, Shift shift, HandoffClosing closing, DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        var existing = await database.Handoffs.SingleOrDefaultAsync(
            handoff => handoff.ShiftId == shift.Id, cancellationToken);
        var end = shift.EndedAt!.Value;
        // Com o aparelho adiantado, os registros do turno têm a hora dele. No encerrado sozinho, o que passa do
        // limite já é de outro turno.
        var factsEnd = !shift.AutoClosed && closing.DeviceEndedAt > end ? closing.DeviceEndedAt : end;
        var content = await HandoffBuilder.BuildAsync(
            database, patient, shift, end, factsEnd, now, cancellationToken);
        var handoff = existing ?? Create(database, shift, closing.Input?.Id);
        Fill(handoff, content, now);
        handoff.ClosedByUserId = closing.UserId;
        var (pending, notDone) = await DecideAsync(
            database, patient, handoff.Id, content, closing, now, cancellationToken);
        handoff.Pending = pending;
        Summarize(handoff, content, notDone);
        await WriteAsync(database, handoff, shift, closing, cancellationToken);

        // O recado que chega depois precisa ser lido de novo.
        if (existing is not null)
        {
            database.RemoveRange(await database.HandoffAcks
                .Where(ack => ack.HandoffId == handoff.Id)
                .ToListAsync(cancellationToken));
        }
    }

    /// <summary>Sem recado, sem IA e com tudo passado adiante (contrato 5.3).</summary>
    public static async Task CloseBySystemAsync(
        ZelarDbContext database, Shift shift, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var patient = (await database.Patients.FindAsync([shift.PatientId], cancellationToken))!;
        var content = await HandoffBuilder.BuildAsync(
            database, patient, shift, shift.EndedAt!.Value, factsEnd: shift.EndedAt.Value, now, cancellationToken);
        var handoff = Create(database, shift, id: null, bySystem: true);
        Fill(handoff, content, now);
        Summarize(handoff, content, []);
        handoff.Pending = [.. content.Pending.Select(pending => pending with { Decision = Pass(pending) })];
    }

    private static Handoff Create(ZelarDbContext database, Shift shift, Guid? id, bool bySystem = false)
    {
        if (id == Guid.Empty)
        {
            throw RecordRules.Invalid();
        }

        var handoff = new Handoff
        {
            Id = id ?? Guid.CreateVersion7(),
            PatientId = shift.PatientId,
            ShiftId = shift.Id,
            FromUserId = shift.UserId,
            ShiftStart = shift.StartedAt!.Value,
            ClosedBySystem = bySystem,
        };
        database.Add(handoff);
        return handoff;
    }

    private static void Fill(Handoff handoff, HandoffContent content, DateTimeOffset now)
    {
        handoff.ShiftEnd = content.End;
        handoff.SentAt = content.End;
        handoff.ReceivedAt = now;
        handoff.ToUserId = content.ToUserId;
        handoff.Upcoming = content.Upcoming;
    }

    private static void Summarize(Handoff handoff, HandoffContent content, IEnumerable<CareRecord> added)
    {
        handoff.OriginalSummary = HandoffSummary.Write(content.Facts, added);
        handoff.Summary = handoff.OriginalSummary;
    }

    /// <summary>O recado e o resumo editado, que só o dono do turno muda.</summary>
    private static async Task WriteAsync(
        ZelarDbContext database, Handoff handoff, Shift shift, HandoffClosing closing,
        CancellationToken cancellationToken)
    {
        var note = closing.Input?.Note?.Trim();
        var summary = closing.UserId == shift.UserId ? closing.Input?.Summary?.Trim() : null;
        var isEdited = summary is not null && summary != handoff.OriginalSummary;
        if (string.IsNullOrEmpty(note) && !isEdited)
        {
            return;
        }

        await PatientAccess.RequireConsentAsync(database, shift.PatientId, cancellationToken);
        RecordRules.CheckLength(note, MaxNoteLength);
        handoff.Note = string.IsNullOrEmpty(note) ? null : note;
        if (isEdited)
        {
            RecordRules.CheckLength(summary, MaxSummaryLength);
            handoff.Summary = summary!;
            handoff.SummaryEditedByUserId = closing.UserId;
        }
    }

    private static PendingDecision Pass(PendingItem pending) => new(pending.Id, Decision.Pass);

    /// <summary>
    /// Sem decisão, passa adiante. "Não será feito" vira registro "não feito"; o que outro já registrou é ignorado.
    /// </summary>
    private static async Task<(PendingItem[] Pending, List<CareRecord> NotDone)> DecideAsync(
        ZelarDbContext database, Patient patient, Guid handoffId, HandoffContent content, HandoffClosing closing,
        DateTimeOffset now, CancellationToken cancellationToken)
    {
        var decisions = closing.Input?.Decisions ?? [];
        if (decisions.Contains(null))
        {
            throw RecordRules.Invalid();
        }

        var wontDo = decisions.Where(decision => decision.Decision == Decision.WontDo)
            .DistinctBy(decision => decision.PendingId)
            .ToDictionary(decision => decision.PendingId);
        var itemsByPending = wontDo.Values.ToDictionary(
            decision => decision.PendingId, decision => Check(decision, content.Items));
        var decided = new List<PendingItem>();
        var notDone = new List<CareRecord>();
        foreach (var pending in content.Pending)
        {
            if (!wontDo.TryGetValue(pending.Id, out var decision))
            {
                decided.Add(pending with { Decision = Pass(pending) });
                continue;
            }

            notDone.Add(await RecordNotDoneAsync(
                database, patient, handoffId, pending, itemsByPending[pending.Id], decision.Reason!, closing, now,
                cancellationToken));
            decided.Add(pending with { Decision = decision with { Reason = decision.Reason!.Trim() } });
        }

        return ([.. decided], notDone);
    }

    /// <returns>O item do plano da tarefa que não será feita.</returns>
    private static PlanItem Check(PendingDecision decision, IReadOnlyList<PlanItem> items)
    {
        if (string.IsNullOrWhiteSpace(decision.Reason))
        {
            throw new ApiError(409, "reason_required", "Informe o motivo.");
        }

        var (itemId, date, time) = RecordRules.ParseTaskId(decision.PendingId);
        return items.FirstOrDefault(item => item.Id == itemId) is { } found && DayTasks.HasDose(found, date, time)
            ? found
            : throw new ApiError(409, "handoff_outdated", "A passagem está desatualizada. Abra de novo e confira.");
    }

    private static async Task<CareRecord> RecordNotDoneAsync(
        ZelarDbContext database, Patient patient, Guid handoffId, PendingItem pending, PlanItem item, string reason,
        HandoffClosing closing, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var draft = new RecordDraft(
            RecordId(handoffId, pending.Id), RecordStatus.NotDone, closing.EndedAt, closing.CreatedAt,
            RecordData.Skipped(PlanQueries.At(item, pending.DueAt)), pending.Id, reason);
        return await RecordWriter.AddAsync(
            database, closing.UserId, patient, closing.Roles, draft, closing.Origin, now, cancellationToken);
    }

    /// <summary>Derivado da passagem e da tarefa, para o mesmo "não será feito" não se repetir.</summary>
    private static Guid RecordId(Guid handoffId, string taskId) =>
        new(SHA256.HashData(Encoding.UTF8.GetBytes($"{handoffId}|{taskId}")).AsSpan(0, 16));
}
