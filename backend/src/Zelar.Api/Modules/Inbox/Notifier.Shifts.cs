using Microsoft.EntityFrameworkCore;
using Zelar.Api.Data;
using Zelar.Api.Modules.Shifts;
using Zelar.Api.Modules.Team;

namespace Zelar.Api.Modules.Inbox;

public static partial class Notifier
{
    /// <summary>Um cuidador começou um turno que não estava na escala (contrato 5.2).</summary>
    public static async Task UnscheduledShiftAsync(
        ZelarDbContext database, Shift shift, DateTimeOffset now, CancellationToken cancellationToken) =>
        await ShiftNoticeAsync(
            database, shift, $"shift_off_schedule:{shift.Id}", "Turno fora da escala",
            $"{await NameAsync(database, shift.UserId, cancellationToken)} começou um turno.", now,
            cancellationToken);

    public static async Task ShiftDeclinedAsync(
        ZelarDbContext database, IReadOnlyList<Shift> shifts, DateTimeOffset now,
        CancellationToken cancellationToken, bool endsSeries = false)
    {
        var shift = shifts[0];
        var name = await NameAsync(database, shift.UserId, cancellationToken);
        var periods = await PeriodsAsync(database, shifts, now, cancellationToken);
        await ShiftNoticeAsync(
            database, shift, $"shift_declined:{shift.Id}:{shift.UserId}", "Plantão voltou a vago",
            endsSeries ? $"{name} não pode: {periods}. A série foi encerrada." : $"{name} não pode: {periods}.", now,
            cancellationToken);
    }

    /// <summary>
    /// Um aviso por ação: o de uma série diz quantos vieram junto e responde por todos eles.
    /// </summary>
    public static async Task ShiftScheduledAsync(
        ZelarDbContext database, IReadOnlyList<Shift> shifts, InboxKind kind, Guid actorId, DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        if (shifts.Count == 0 || shifts[0].UserId == actorId)
        {
            return;
        }

        var shift = shifts[0];
        var (subjectType, subjectId) = shift.SeriesId is { } seriesId
            ? (SubjectTypes.ShiftSeries, seriesId)
            : (SubjectTypes.Shift, shift.Id);
        var (key, title) = kind == InboxKind.ShiftChanged
            ? ("shift_changed", "Plantão alterado")
            : ("shift_assigned", "Plantão escalado");
        await NotifyAsync(
            database,
            new(shift.PatientId, kind, subjectType, subjectId.ToString(), $"{key}:{shift.Id}", title,
                await PeriodsAsync(database, shifts, now, cancellationToken), now),
            [shift.UserId], now, cancellationToken);
    }

    /// <summary>
    /// O lembrete de turno sem confirmação toma o lugar do "Plantão escalado" (ou "alterado") que ainda pedia a mesma
    /// resposta: fica um pedido por turno e pessoa. O da série também sai; o resto dela se confirma pela Escala.
    /// </summary>
    public static async Task ShiftRequestSupersededAsync(
        ZelarDbContext database, Guid shiftId, IReadOnlyCollection<Guid> recipients, DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        var seriesId = await database.Shifts.Where(shift => shift.Id == shiftId)
            .Select(shift => shift.SeriesId)
            .SingleAsync(cancellationToken);
        var (shiftText, seriesText) = (shiftId.ToString(), seriesId?.ToString());
        var earlier = await database.InboxItems
            .Where(item => recipients.Contains(item.RecipientUserId) && item.ResolvedAt == null && item.Pending
                && (item.Kind == InboxKind.ShiftAssigned || item.Kind == InboxKind.ShiftChanged)
                && ((item.SubjectType == SubjectTypes.Shift && item.SubjectId == shiftText)
                    || (item.SubjectType == SubjectTypes.ShiftSeries && item.SubjectId == seriesText)))
            .ToListAsync(cancellationToken);
        await CloseAsync(database, earlier, now, cancellationToken);
    }

    /// <summary>
    /// Confirmado, iniciado ou cancelado: nada mais a pedir sobre o turno. O aviso de uma série espera até não
    /// sobrar plantão dela sem resposta.
    /// </summary>
    public static async Task ShiftsSettledAsync(
        ZelarDbContext database, IReadOnlyCollection<Shift> shifts, DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        await ResolveAsync(
            database, SubjectTypes.Shift, [.. shifts.Select(shift => shift.Id.ToString())], now, cancellationToken);
        // Só confirmar não tira o lembrete de início nem o "Turno não iniciado".
        var startedOrCanceled = shifts.Where(shift => shift.StartedAt is not null || shift.CanceledAt is not null);
        await ResolveAsync(
            database, SubjectTypes.ShiftStart, [.. startedOrCanceled.Select(shift => shift.Id.ToString())], now,
            cancellationToken);
        foreach (var seriesId in shifts.Select(shift => shift.SeriesId).OfType<Guid>().Distinct())
        {
            if ((await ShiftAnswers.UnansweredAsync(database, seriesId, now, cancellationToken)).Count == 0)
            {
                await ResolveAsync(
                    database, SubjectTypes.ShiftSeries, [seriesId.ToString()], now, cancellationToken);
            }
        }
    }

    public static async Task ShiftRequestedAsync(
        ZelarDbContext database, ShiftRequest request, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var name = await NameAsync(database, request.UserId, cancellationToken);
        var period = await LabelAsync(
            database, request.PatientId, new(request.Start, request.End), cancellationToken);
        await NotifyAsync(
            database,
            new(request.PatientId, InboxKind.VolunteerRequested, SubjectTypes.ShiftRequest, request.Id.ToString(),
                $"volunteer:{request.Id}", $"{name} se prontificou", period, now),
            await MembersAsync(database, request.PatientId, request.UserId, cancellationToken, Role.Responsible),
            now, cancellationToken);
    }

    public static async Task ShiftRequestAnsweredAsync(
        ZelarDbContext database, ShiftRequest request, DateTimeOffset now, CancellationToken cancellationToken)
    {
        await RequestsClosedAsync(database, [request], now, cancellationToken);
        var title = request.Status == ShiftRequestStatus.Accepted
            ? "Seu plantão foi aprovado"
            : "Seu pedido de plantão foi recusado";
        var period = await LabelAsync(
            database, request.PatientId, new(request.Start, request.End), cancellationToken);
        await NotifyAsync(
            database,
            new(request.PatientId, InboxKind.RequestAnswered, SubjectTypes.ShiftRequest, request.Id.ToString(),
                $"request_answered:{request.Id}", title, period, now),
            [request.UserId], now, cancellationToken);
    }

    public static Task RequestsClosedAsync(
        ZelarDbContext database, IEnumerable<ShiftRequest> requests, DateTimeOffset now,
        CancellationToken cancellationToken) =>
        ResolveAsync(
            database, SubjectTypes.ShiftRequest, [.. requests.Select(request => request.Id.ToString())], now,
            cancellationToken, InboxKind.VolunteerRequested);

    private static async Task ShiftNoticeAsync(
        ZelarDbContext database, Shift shift, string dedupKey, string title, string detail, DateTimeOffset now,
        CancellationToken cancellationToken) =>
        await NotifyAsync(
            database,
            new(shift.PatientId, InboxKind.ShiftOffSchedule, SubjectTypes.ShiftNotice, shift.Id.ToString(),
                dedupKey, title, detail, now),
            await MembersAsync(database, shift.PatientId, shift.UserId, cancellationToken, Role.Responsible), now,
            cancellationToken);

    /// <summary>O primeiro período e quantos vieram junto.</summary>
    private static async Task<string> PeriodsAsync(
        ZelarDbContext database, IReadOnlyList<Shift> shifts, DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        var first = await LabelAsync(database, shifts[0].PatientId, shifts[0].PeriodAt(now), cancellationToken);
        return shifts.Count == 1 ? first : $"{first}, e mais {shifts.Count - 1}";
    }

    private static async Task<string> LabelAsync(
        ZelarDbContext database, Guid patientId, TimeRange period, CancellationToken cancellationToken)
    {
        var patient = await database.Patients.FindAsync([patientId], cancellationToken);
        return ShiftRules.Label(period, patient!.TimeZone);
    }
}
