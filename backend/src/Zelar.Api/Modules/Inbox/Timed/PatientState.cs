using Microsoft.EntityFrameworkCore;
using Zelar.Api.Data;
using Zelar.Api.Modules.Patients;
using Zelar.Api.Modules.Plan;
using Zelar.Api.Modules.Records;
using Zelar.Api.Modules.Shifts;
using Zelar.Api.Modules.Shopping;
using Zelar.Api.Modules.Team;

namespace Zelar.Api.Modules.Inbox;

/// <summary>O que os avisos por horário precisam saber de um paciente.</summary>
public record PatientState(
    Patient Patient, bool HasConsent, Membership[] Members, PlanItem[] Items, CareRecord[] Records,
    Shift[] Shifts, CoverageWindow[] Windows, IReadOnlySet<Guid> UnansweredSeries, InboxItem[] Open,
    ShoppingItem[] NewSupplies)
{
    /// <summary>Sem consentimento ou em exclusão, nada novo é avisado.</summary>
    public bool IsActive => HasConsent && Patient.DeleteAt is null;

    public Guid[] MembersWith(Role role) =>
        [.. Members.Where(member => member.Roles.Contains(role)).Select(member => member.UserId)];

    public bool IsMember(Guid userId) => Members.Any(member => member.UserId == userId);

    /// <summary>Os profissionais; sem nenhum, os responsáveis.</summary>
    public Guid[] ProfessionalsOrResponsibles()
    {
        Guid[] professionals =
            [.. Members.Where(member => Membership.IsProfessional(member.Roles)).Select(member => member.UserId)];
        return professionals.Length > 0 ? professionals : MembersWith(Role.Responsible);
    }

    /// <summary>Quem está em turno; sem turno, como em <see cref="ProfessionalsOrResponsibles"/>.</summary>
    public Guid[] OnDuty()
    {
        Guid[] onShift =
        [
            .. Shifts.Where(shift => shift.StartedAt is not null && shift.EndedAt is null && IsMember(shift.UserId))
                .Select(shift => shift.UserId),
        ];
        return onShift.Length > 0 ? onShift : ProfessionalsOrResponsibles();
    }

    /// <summary>Lê tudo de uma vez, para todos os pacientes ou só um. Só os avisos abertos são rastreados.</summary>
    public static async Task<PatientState[]> LoadAsync(
        ZelarDbContext database, Guid? only, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var patients = await database.Patients.AsNoTracking()
            .Where(patient => only == null || patient.Id == only)
            .ToListAsync(cancellationToken);
        var ids = patients.Select(patient => patient.Id).ToList();
        var consented = await database.Consents.Active()
            .Where(consent => ids.Contains(consent.PatientId))
            .Select(consent => consent.PatientId)
            .ToListAsync(cancellationToken);
        var members = (await database.Memberships.AsNoTracking()
            .Where(member => ids.Contains(member.PatientId) && member.RemovedAt == null)
            .ToListAsync(cancellationToken)).ToLookup(member => member.PatientId);
        var items = (await database.PlanItems.AsNoTracking().Include(item => item.Versions)
            .Where(item => ids.Contains(item.PatientId))
            .ToListAsync(cancellationToken)).ToLookup(item => item.PatientId);
        var records = (await RecentRecords(database, ids, now).ToListAsync(cancellationToken))
            .ToLookup(record => record.PatientId);
        var windows = (await database.CoverageWindows.AsNoTracking()
            .Where(window => ids.Contains(window.PatientId))
            .ToListAsync(cancellationToken)).ToLookup(window => window.PatientId);
        var series = await UnansweredSeriesAsync(database, ids, now, cancellationToken);
        var open = await database.InboxItems
            .Where(item => ids.Contains(item.PatientId) && item.ResolvedAt == null
                && StaleNotices.Kinds.Contains(item.Kind))
            .ToListAsync(cancellationToken);
        var shifts = (await RelevantShifts(database, ids, open, now).ToListAsync(cancellationToken))
            .ToLookup(shift => shift.PatientId);
        var supplies = (await RecentSupplies(database, ids, now).ToListAsync(cancellationToken))
            .ToLookup(item => item.PatientId);
        var openByPatient = open.ToLookup(item => item.PatientId);
        return
        [
            .. patients.Select(patient => new PatientState(
                patient, consented.Contains(patient.Id), [.. members[patient.Id]], [.. items[patient.Id]],
                [.. records[patient.Id]], [.. shifts[patient.Id]], [.. windows[patient.Id]], series,
                [.. openByPatient[patient.Id]], [.. supplies[patient.Id]])),
        ];
    }

    /// <summary>Os itens sem urgência que ainda faltam, pedidos desde o resumo anterior, com folga.</summary>
    private static IQueryable<ShoppingItem> RecentSupplies(
        ZelarDbContext database, List<Guid> patientIds, DateTimeOffset now)
    {
        var since = now.AddDays(-2);
        return database.ShoppingItems.AsNoTracking().Where(item => patientIds.Contains(item.PatientId)
            && !item.Urgent && item.ReceivedAt >= since
            && (item.Status == ShoppingStatus.Open || item.Status == ShoppingStatus.Claimed));
    }

    /// <summary>Os das doses que ainda podem pedir aviso e os de hoje, para o resumo.</summary>
    private static IQueryable<CareRecord> RecentRecords(
        ZelarDbContext database, List<Guid> patientIds, DateTimeOffset now)
    {
        var (since, date) = (now.AddDays(-2), DateOnly.FromDateTime(now.UtcDateTime).AddDays(-4));
        return database.CareRecords.AsNoTracking().Where(record => patientIds.Contains(record.PatientId)
            && record.DeletedAt == null && (record.ScheduledDate >= date || record.At >= since));
    }

    /// <summary>Os não cancelados em andamento, recentes, da semana que vem ou de um aviso aberto.</summary>
    private static IQueryable<Shift> RelevantShifts(
        ZelarDbContext database, List<Guid> patientIds, IEnumerable<InboxItem> open, DateTimeOffset now)
    {
        var (from, to) = (now.AddDays(-2), now.AddDays(9));
        var notified = open
            .Where(item => item.SubjectType is SubjectTypes.Shift or SubjectTypes.ShiftStart)
            .Select(item => Guid.Parse(item.SubjectId))
            .ToList();
        return database.Shifts.AsNoTracking().Where(shift => patientIds.Contains(shift.PatientId)
            && shift.CanceledAt == null
            && (notified.Contains(shift.Id) || (shift.StartedAt != null && shift.EndedAt == null)
                || ((shift.PlannedStart ?? shift.StartedAt) < to && (shift.PlannedEnd ?? shift.EndedAt) > from)));
    }

    /// <summary>As séries com algum dia futuro esperando resposta.</summary>
    private static async Task<HashSet<Guid>> UnansweredSeriesAsync(
        ZelarDbContext database, List<Guid> patientIds, DateTimeOffset now, CancellationToken cancellationToken) =>
        [.. await database.Shifts
            .Where(shift => patientIds.Contains(shift.PatientId) && shift.SeriesId != null && shift.CanceledAt == null
                && shift.ConfirmedAt == null && shift.StartedAt == null && shift.PlannedStart > now)
            .Select(shift => shift.SeriesId!.Value)
            .Distinct()
            .ToListAsync(cancellationToken)];
}
