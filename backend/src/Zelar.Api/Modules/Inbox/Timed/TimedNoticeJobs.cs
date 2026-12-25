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
    private record Changes(Guid PatientId, DueNotice[] Missing, InboxItem[] Stale);

    public static async Task RunAsync(
        ZelarDbContext database, DateTimeOffset now, ILogger logger, CancellationToken cancellationToken)
    {
        database.ChangeTracker.Clear();
        var changed = await FindChangesAsync(database, null, now, logger, cancellationToken);
        database.ChangeTracker.Clear();
        var ids = changed.Select(changes => changes.PatientId).ToList();
        await PatientJobs.ForEachAsync(
            database, database.Patients.Where(patient => ids.Contains(patient.Id)).Select(patient => patient.Id),
            logger,
            async patient =>
            {
                foreach (var changes in await FindChangesAsync(database, patient.Id, now, logger, cancellationToken))
                {
                    await ApplyAsync(database, changes, now, cancellationToken);
                }
            },
            cancellationToken);
    }

    private static async Task<Changes[]> FindChangesAsync(
        ZelarDbContext database, Guid? patientId, DateTimeOffset now, ILogger logger,
        CancellationToken cancellationToken)
    {
        var states = await PatientState.LoadAsync(database, patientId, now, cancellationToken);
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
            }).Where(plan => plan.Missing.Length > 0 || plan.Stale.Length > 0),
        ];
    }

    /// <summary>A falha no cálculo de um paciente não impede os demais.</summary>
    private static Changes? PlanOf(PatientState state, DateTimeOffset now, ILogger logger)
    {
        try
        {
            var facts = TimedFacts.From(state, now);
            return new(
                state.Patient.Id,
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
