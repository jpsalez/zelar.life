using Microsoft.EntityFrameworkCore;
using Zelar.Api.Common;
using Zelar.Api.Modules.Handoff;
using Zelar.Api.Modules.Patients;
using Zelar.Api.Modules.Records;
using Zelar.Api.Modules.Shifts;
using Zelar.Api.Modules.Team;

namespace Zelar.Api.Modules.Reports;

/// <summary>O relatório do cuidado: turnos, tarefas e passagens.</summary>
public static class CareSections
{
    public static async Task<ReportBlock[]> AllAsync(
        ReportData data, SourceBook book, CancellationToken cancellationToken)
    {
        ReportBlock[] blocks = [await ShiftsAsync(data, book, cancellationToken), Tasks(data, book)];
        // Familiar que não cuida não vê passagens (contrato 9.2).
        return data.Roles is [Role.Family]
            ? blocks
            : [.. blocks, await HandoffsAsync(data, book, cancellationToken)];
    }

    /// <summary>Os realizados que começaram no período (o noturno é do dia do início) e os horários vagos.</summary>
    private static async Task<ReportBlock> ShiftsAsync(
        ReportData data, SourceBook book, CancellationToken cancellationToken)
    {
        var (from, to) = (data.Period.From, data.Period.To);
        var shifts = await data.Database.Shifts.AsNoTracking()
            .Where(shift => shift.PatientId == data.Patient.Id && shift.CanceledAt == null && shift.EndedAt != null
                && shift.StartedAt != null && shift.LocalDate >= from && shift.LocalDate <= to)
            .OrderBy(shift => shift.StartedAt).ThenBy(shift => shift.Id)
            .ToListAsync(cancellationToken);
        var items = shifts.Select(shift => ShiftItem(data, shift, book)).ToArray();
        var gaps = await GapsAsync(data, cancellationToken);
        var coverage = gaps.Length == 0 ? [] : book.CiteCoverage();
        var facts = new List<ReportFact>();
        if (items.Length > 0)
        {
            Guid[] sources = [.. items.SelectMany(item => item.Sources)];
            var worked = shifts.Aggregate(
                TimeSpan.Zero, (total, shift) => total + Length(shift.StartedAt!.Value, shift.EndedAt!.Value));
            facts.Add(new("Turnos realizados", $"{items.Length}", sources));
            facts.Add(new("Horas de turno", ReportFormat.Duration(worked), sources));
        }

        if (gaps.Length > 0)
        {
            var vacant = gaps.Aggregate(TimeSpan.Zero, (total, gap) => total + Length(gap.Start, gap.End));
            facts.Add(new("Horários sem ninguém", $"{gaps.Length}", coverage));
            facts.Add(new("Horas sem ninguém", ReportFormat.Duration(vacant), coverage));
        }

        return new("shifts", "Turnos")
        {
            Facts = [.. facts],
            Items = [.. items, .. gaps.Select(gap => GapItem(data, gap, coverage))],
        };
    }

    private static ReportItem ShiftItem(ReportData data, Shift shift, SourceBook book)
    {
        var (start, end) = (shift.StartedAt!.Value, shift.EndedAt!.Value);
        var zone = data.Period.TimeZone;
        var name = data.Names[shift.UserId];
        var text = $"{name}: de {PatientTime.DayAndTime(start, zone)} até {PatientTime.DayAndTime(end, zone)} "
            + $"({ReportFormat.Duration(Length(start, end))})."
            + (shift.Unscheduled ? " Fora da escala." : "")
            + (shift.AutoClosed ? " Encerrado pelo sistema." : "");
        return new(start, text, name, book.CiteEvent(new(shift.Id, start, name, $"Turno. {text}")));
    }

    /// <summary>
    /// Já passados e desde que o paciente existe: a cobertura de hoje menos o que foi de fato trabalhado. A regra 19
    /// de 04-turnos, que conta o turno marcado, é a da escala por vir.
    /// </summary>
    private static async Task<TimeRange[]> GapsAsync(ReportData data, CancellationToken cancellationToken)
    {
        var (from, to, range, _) = data.Period;
        var worked = await data.Database.Shifts.AsNoTracking()
            .Where(shift => shift.PatientId == data.Patient.Id && shift.CanceledAt == null
                && shift.StartedAt < range.End && (shift.EndedAt == null || shift.EndedAt > range.Start))
            .ToListAsync(cancellationToken);
        var windows = await PatientEndpoints.CoverageAsync(data.Database, data.Patient.Id, cancellationToken);
        var gaps = Coverage.Gaps(
            data.Patient, windows,
            [.. worked.Select(shift => new TimeRange(shift.StartedAt!.Value, shift.EndedAt ?? data.Now))],
            from, to.AddDays(1));
        return
        [
            .. Coverage.Merge(gaps)
                .Select(gap => new TimeRange(
                    gap.Start > data.Patient.CreatedAt ? gap.Start : data.Patient.CreatedAt,
                    gap.End < data.Now ? gap.End : data.Now))
                .Where(gap => gap.End > gap.Start),
        ];
    }

    private static ReportItem GapItem(ReportData data, TimeRange gap, Guid[] sources) => new(
        gap.Start,
        $"Sem ninguém de {PatientTime.DayAndTime(gap.Start, data.Period.TimeZone)} até "
        + $"{PatientTime.DayAndTime(gap.End, data.Period.TimeZone)}.",
        "Sistema", sources);

    /// <summary>Contados por minuto cheio, para a soma bater com os horários mostrados.</summary>
    private static TimeSpan Length(DateTimeOffset start, DateTimeOffset end) => TimeSpan.FromMinutes(
        end.UtcTicks / TimeSpan.TicksPerMinute - start.UtcTicks / TimeSpan.TicksPerMinute);

    private static ReportBlock Tasks(ReportData data, SourceBook book)
    {
        var doses = DoseLog.Of(data);
        return new("tasks", "Tarefas")
        {
            Facts = doses.Length == 0
                ? []
                :
                [
                    .. from row in TaskSituations.All
                       let counted = doses.Where(dose => row.Counts(dose.Status)).ToArray()
                       // Sem nenhuma na situação, o zero se apoia em todas.
                       let cited = counted.Length > 0 ? counted : doses
                       select new ReportFact(row.Task, $"{counted.Length}", LoggedDose.CiteAll(cited, book)),
                ],
            Items = [.. UnfinishedDoses.Items(data, doses, book)],
        };
    }

    private static async Task<ReportBlock> HandoffsAsync(
        ReportData data, SourceBook book, CancellationToken cancellationToken)
    {
        var (start, end) = (data.Period.Range.Start, data.Period.Range.End);
        var visible = await HandoffQueries.VisibleAsync(
            data.Database, data.ViewerId, data.Patient.Id, data.Now, cancellationToken);
        var handoffs = await visible
            .Where(handoff => handoff.ShiftStart >= start && handoff.ShiftStart < end)
            .OrderBy(handoff => handoff.SentAt).ThenBy(handoff => handoff.Id)
            .ToListAsync(cancellationToken);
        var items = handoffs.Select(handoff =>
        {
            var by = data.Names[handoff.FromUserId];
            var text = HandoffText(handoff);
            // Conta o dia do turno, que está no período; o envio pode ser já no seguinte.
            var sources = book.CiteEvent(
                new(handoff.Id, handoff.SentAt, by, $"Passagem de turno. {text}"), handoff.ShiftStart);
            return new ReportItem(handoff.SentAt, text, by, sources);
        }).ToArray();
        return new("handoffs", "Passagens")
        {
            Facts = items.Length == 0
                ? []
                : [new("Passagens", $"{items.Length}", [.. items.SelectMany(item => item.Sources)])],
            Items = items,
        };
    }

    private static string HandoffText(Handoff.Handoff handoff)
    {
        string[] parts =
        [
            handoff.Summary,
            string.IsNullOrWhiteSpace(handoff.Note) ? "" : $"Recado: {handoff.Note}",
            handoff.Pending.Length == 0
                ? ""
                : $"Pendências: {string.Join(", ", handoff.Pending.Select(pending => pending.Title))}",
        ];
        var text = string.Join('\n', parts.Where(part => part.Length > 0));
        return text.Length > 0 ? text : "Sem resumo.";
    }
}
