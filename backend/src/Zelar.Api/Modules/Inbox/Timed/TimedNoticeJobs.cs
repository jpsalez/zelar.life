using Microsoft.EntityFrameworkCore;
using Zelar.Api.Data;
using Zelar.Api.Jobs;

namespace Zelar.Api.Modules.Inbox;

/// <summary>
/// Os avisos por horário. A primeira passada, sem travas, acha os pacientes com algo a mudar; cada um é relido e
/// gravado travado, e a chave única impede repetir.
/// </summary>
public static class TimedNoticeJobs
{
    private record Changes(TimedFacts Facts, DueNotice[] Missing, InboxItem[] Stale);

    /// <returns>Os pacientes em que não havia o que mudar.</returns>
    public static async Task<TimedFacts[]> RunAsync(
        ZelarDbContext database, List<Guid> patientIds, DateTimeOffset now, ILogger logger,
        CancellationToken cancellationToken)
    {
        database.ChangeTracker.Clear();
        var states = await PatientState.LoadAsync(database, patientIds, now, cancellationToken);
        var plans = await PlanAsync(database, states, now, logger, cancellationToken);
        database.ChangeTracker.Clear();
        var ids = plans.Where(HasChanges).Select(plan => plan.Facts.State.Patient.Id).ToList();
        await PatientJobs.ForEachAsync(
            database, database.Patients.Where(patient => ids.Contains(patient.Id)).Select(patient => patient.Id),
            logger,
            async patient =>
            {
                var current = await PatientState.LoadAsync(database, [patient.Id], now, cancellationToken);
                foreach (var changes in await PlanAsync(database, current, now, logger, cancellationToken))
                {
                    await ApplyAsync(database, changes, now, cancellationToken);
                }
            },
            cancellationToken);
        return [.. plans.Where(plan => !HasChanges(plan)).Select(plan => plan.Facts)];
    }

    private static bool HasChanges(Changes changes) => changes.Missing.Length > 0 || changes.Stale.Length > 0;

    private static async Task<Changes[]> PlanAsync(
        ZelarDbContext database, PatientState[] states, DateTimeOffset now, ILogger logger,
        CancellationToken cancellationToken)
    {
        var plans = states.Select(state => PlanOf(state, now, logger)).OfType<Changes>().ToList();
        var keys = plans.SelectMany(plan => plan.Missing).Select(due => due.Notice.DedupKey).Distinct().ToList();
        var sent = (await database.InboxItems
            .Where(item => keys.Contains(item.DedupKey))
            .Select(item => new { item.DedupKey, item.RecipientUserId })
            .ToListAsync(cancellationToken))
            .Select(item => (item.DedupKey, item.RecipientUserId))
            .ToHashSet();
        return
        [
            .. plans.Select(plan => plan with
            {
                Missing =
                [
                    .. plan.Missing.Where(due => due.Recipients.Any(
                        recipient => !sent.Contains((due.Notice.DedupKey, recipient)))),
                ],
            }),
        ];
    }

    /// <summary>A falha no cálculo de um paciente não impede os demais.</summary>
    private static Changes? PlanOf(PatientState state, DateTimeOffset now, ILogger logger)
    {
        try
        {
            var facts = TimedFacts.From(state, now);
            return new(
                facts,
                [.. DoseNotices.Due(facts), .. ShiftNotices.Due(facts), .. DailySummary.Due(facts)],
                StaleNotices.Of(facts));
        }
        catch (Exception)
        {
            // Sem a exceção: a mensagem pode trazer dado de saúde.
            logger.LogError("Falha ao calcular os avisos do paciente {PatientId}", state.Patient.Id);
            return null;
        }
    }

    /// <summary>O "Turno sem confirmação" de quem foi escalado; o dos responsáveis só informa.</summary>
    private static bool AsksForConfirmation(Notice notice) =>
        notice is { Kind: InboxKind.ShiftUnconfirmed, Pending: not false };

    private static async Task ApplyAsync(
        ZelarDbContext database, Changes changes, DateTimeOffset now, CancellationToken cancellationToken)
    {
        foreach (var due in changes.Missing)
        {
            await Notifier.NotifyAsync(database, due.Notice, due.Recipients, now, cancellationToken);
            if (AsksForConfirmation(due.Notice))
            {
                await Notifier.ShiftRequestSupersededAsync(
                    database, Guid.Parse(due.Notice.SubjectId), due.Recipients, now, cancellationToken);
            }
        }

        // O horário que voltar a ficar vago é avisado de novo: o aviso sai em vez de só ser resolvido.
        database.RemoveRange(changes.Stale.Where(item => item.Kind == InboxKind.ShiftVacant));
        await Notifier.CloseAsync(
            database, [.. changes.Stale.Where(item => item.Kind != InboxKind.ShiftVacant)], now, cancellationToken);
    }
}
