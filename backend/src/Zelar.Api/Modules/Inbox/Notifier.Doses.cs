using Microsoft.EntityFrameworkCore;
using Zelar.Api.Common;
using Zelar.Api.Data;
using Zelar.Api.Modules.Records;

namespace Zelar.Api.Modules.Inbox;

public static partial class Notifier
{
    /// <summary>A dose registrada não tem mais lembrete; o atraso mostra quando foi feita.</summary>
    public static async Task DoseRecordedAsync(
        ZelarDbContext database, CareRecord record, string timeZone, DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        var items = await DoseItems(database, record).Where(item => item.ResolvedAt == null)
            .ToListAsync(cancellationToken);
        if (record.Status is RecordStatus.Done or RecordStatus.Partial)
        {
            // Só o atraso tem a hora do fato no fim da tolerância; feito antes dela, não foi com atraso.
            foreach (var late in items.Where(item => InboxRules.IsLateDose(item.Kind) && record.At > item.HappenedAt))
            {
                late.Outcome = $"Feito com atraso ({PatientTime.Clock(record.At, timeZone)})";
            }
        }

        await CloseAsync(database, items, now, cancellationToken);
    }

    /// <summary>Corrigido para "não feito", o atraso deixa de dizer que foi feito.</summary>
    public static async Task DoseNotTakenAsync(
        ZelarDbContext database, CareRecord record, CancellationToken cancellationToken)
    {
        foreach (var item in await DoseItems(database, record).ToListAsync(cancellationToken))
        {
            item.Outcome = null;
        }
    }

    /// <summary>
    /// Desfeito o único registro: o atraso volta a pedir ação, e o lembrete sai para o agendador o recriar se ainda
    /// for hora.
    /// </summary>
    public static async Task DoseUnrecordedAsync(
        ZelarDbContext database, CareRecord record, CancellationToken cancellationToken)
    {
        foreach (var item in await DoseItems(database, record).ToListAsync(cancellationToken))
        {
            // O de quem encerrou o turno já está com outra pessoa.
            if (item.Outcome == HandedOver)
            {
                continue;
            }

            if (!InboxRules.IsLateDose(item.Kind))
            {
                database.Remove(item);
                continue;
            }

            item.ResolvedAt = null;
            item.Outcome = null;
        }
    }

    private static IQueryable<InboxItem> DoseItems(ZelarDbContext database, CareRecord record) => Subject(
        database, SubjectTypes.Dose,
        [CareRecordResponse.TaskIdOf(record.PlanItemId!.Value, record.ScheduledDate!.Value, record.ScheduledTime)],
        null);
}
