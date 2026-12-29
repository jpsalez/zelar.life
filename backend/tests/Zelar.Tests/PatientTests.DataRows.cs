using Microsoft.EntityFrameworkCore;
using Zelar.Api.Common;
using Zelar.Api.Data;
using Zelar.Api.Modules.Records;
using Zelar.Api.Modules.Assistant;
using Zelar.Api.Modules.Handoff;
using Zelar.Api.Modules.Plan;
using Zelar.Api.Modules.Reports;
using Zelar.Api.Modules.Shifts;

namespace Zelar.Tests;

/// <summary>Uma linha em cada tabela com dado do paciente, e a contagem delas.</summary>
public sealed partial class PatientTests
{
    private async Task AddPlanRowsAsync(HttpClient client, Guid patientId)
    {
        var medication = await AddItemAsync(client, patientId, "medications", NewMedication());
        // O item do remédio e a linha de um repetido, que aponta para ele.
        await ReadAsync(await PostSupplyAsync(client, patientId, RunningOut(medication)));
        await ReadAsync(await PostSupplyAsync(client, patientId, RunningOut(medication)));
        await ReadAsync(await client.PostAsJsonAsync(Route(patientId, "contacts"), NewContact(), Cancellation));
        await AddCareNoteAsync(patientId);
        await UsingDatabaseAsync(async database =>
        {
            var patient = await database.Patients.SingleAsync(entity => entity.Id == patientId, Cancellation);
            var shift = ScheduledShift(patientId, patient.CreatedByUserId, _clock.Now);
            database.Add(shift);
            await AddHandoffRowsAsync(database, shift);
            database.Add(PendingRequest(patientId, patient.CreatedByUserId));
            database.Add(DailySeries(patientId, patient.CreatedByUserId));
            AddAssistantWrites(database, patientId, patient.CreatedByUserId);
            AddReportRows(database, patientId, patient.CreatedByUserId);
            await database.SaveChangesAsync(Cancellation);
        });
    }

    private void AddAssistantWrites(ZelarDbContext database, Guid patientId, Guid userId)
    {
        var account = new Account
        {
            Id = Guid.CreateVersion7(),
            PatientId = patientId,
            AuthorUserId = userId,
            What = "Discussão",
            OccurredAt = _clock.Now,
            CreatedAt = _clock.Now,
            UpdatedAt = _clock.Now,
        };
        database.Add(account);
        database.Add(new PatientFact
        {
            Id = Guid.CreateVersion7(),
            PatientId = patientId,
            AuthorUserId = userId,
            Text = "Gosta de rádio",
            Via = AuditVia.Form,
            CreatedAt = _clock.Now,
        });
        database.Add(new KnowledgeVector
        {
            Source = KnowledgeSource.Fact,
            SourceId = Guid.CreateVersion7(),
            PatientId = patientId,
            SourceVersion = 1,
            Embedding = ScriptedEmbedder.Of("Gosta de rádio"),
        });
        database.Add(new AgentAction
        {
            Id = Guid.CreateVersion7(),
            PatientId = patientId,
            UserId = userId,
            MessageId = Guid.CreateVersion7(),
            Tool = "save_account",
            Level = 2,
            EntityType = nameof(Account),
            EntityId = account.Id,
            CreatedAt = _clock.Now,
            UndoUntil = _clock.Now,
        });
        database.Add(new PendingAction
        {
            PatientId = patientId,
            UserId = userId,
            MessageId = Guid.CreateVersion7(),
            Tool = "propose_plan_change",
            Command = "{}",
            ExpiresAt = _clock.Now.AddDays(30),
        });
    }

    private void AddReportRows(ZelarDbContext database, Guid patientId, Guid userId)
    {
        var report = new Report
        {
            PatientId = patientId,
            Type = ReportType.Care,
            From = new(2030, 1, 1),
            To = new(2030, 1, 1),
            CreatedByUserId = userId,
            ByResponsible = true,
            CreatedAt = _clock.Now,
            ExpiresAt = _clock.Now.AddMonths(12),
            Header = new("Maria", 87, [], []),
            Blocks = [],
            Sources = [],
            WithoutAi = true,
            Incomplete = false,
        };
        database.Add(report);
        database.Add(new ReportLink
        {
            ReportId = report.Id,
            CreatedByUserId = userId,
            CreatedAt = _clock.Now,
            ExpiresAt = _clock.Now.AddDays(7),
        });
    }

    private async Task AddHandoffRowsAsync(ZelarDbContext database, Shift shift)
    {
        var handoff = new Handoff
        {
            Id = Guid.CreateVersion7(),
            PatientId = shift.PatientId,
            ShiftId = shift.Id,
            FromUserId = shift.UserId,
            ShiftStart = _clock.Now,
        };
        database.Add(handoff);
        database.Add(new HandoffAudio
        {
            Id = Guid.CreateVersion7(),
            PatientId = shift.PatientId,
            ShiftId = shift.Id,
            AuthorUserId = shift.UserId,
            ContentType = "audio/webm",
            SizeBytes = 8,
            Seconds = 1,
            StorageKey = "a",
            CreatedAt = _clock.Now,
            ReceivedAt = _clock.Now,
        });
        database.Add(new HandoffNote
        {
            Id = Guid.CreateVersion7(),
            PatientId = shift.PatientId,
            ShiftId = shift.Id,
            AuthorUserId = shift.UserId,
            Text = "Dormiu bem",
            CreatedAt = _clock.Now,
        });
        database.Add(new HandoffAck
        {
            HandoffId = handoff.Id,
            UserId = shift.UserId,
            ReadAt = _clock.Now,
            ReceivedAt = _clock.Now,
        });
        var version = await database.PlanItemVersions.FirstAsync(
            version => database.PlanItems.Any(
                item => item.Id == version.PlanItemId && item.PatientId == shift.PatientId),
            Cancellation);
        database.Add(new PlanChangeSeen
        {
            PlanItemVersionId = version.Id,
            UserId = shift.UserId,
            SeenAt = _clock.Now,
        });
    }

    private async Task<int[]> CountRowsAsync(Guid patientId)
    {
        int[] counts = [];
        await UsingDatabaseAsync(async database => counts =
        [
            await database.Patients.CountAsync(patient => patient.Id == patientId, Cancellation),
            await database.Memberships.CountAsync(entity => entity.PatientId == patientId, Cancellation),
            await database.Consents.CountAsync(entity => entity.PatientId == patientId, Cancellation),
            await database.CoverageWindows.CountAsync(entity => entity.PatientId == patientId, Cancellation),
            await database.Invitations.CountAsync(entity => entity.PatientId == patientId, Cancellation),
            await database.AuditEntries.CountAsync(entity => entity.PatientId == patientId, Cancellation),
            await database.PlanItems.CountAsync(entity => entity.PatientId == patientId, Cancellation),
            // Sem PatientId: conta também versões órfãs, que um expurgo incompleto deixaria.
            await database.PlanItemVersions.CountAsync(
                version => !database.PlanItems.Any(
                    item => item.Id == version.PlanItemId && item.PatientId != patientId),
                Cancellation),
            await database.CareNotes.CountAsync(entity => entity.PatientId == patientId, Cancellation),
            await database.Contacts.CountAsync(entity => entity.PatientId == patientId, Cancellation),
            await database.CareRecords.CountAsync(entity => entity.PatientId == patientId, Cancellation),
            await database.Shifts.CountAsync(entity => entity.PatientId == patientId, Cancellation),
            await database.ShiftSeries.CountAsync(entity => entity.PatientId == patientId, Cancellation),
            await database.ShiftRequests.CountAsync(entity => entity.PatientId == patientId, Cancellation),
            await database.Handoffs.CountAsync(entity => entity.PatientId == patientId, Cancellation),
            await database.HandoffAudios.CountAsync(entity => entity.PatientId == patientId, Cancellation),
            await database.HandoffNotes.CountAsync(entity => entity.PatientId == patientId, Cancellation),
            // Sem PatientId: contam também as linhas órfãs.
            await database.HandoffAcks.CountAsync(
                ack => !database.Handoffs.Any(
                    handoff => handoff.Id == ack.HandoffId && handoff.PatientId != patientId),
                Cancellation),
            await database.PlanChangesSeen.CountAsync(
                seen => !database.PlanItemVersions.Any(version => version.Id == seen.PlanItemVersionId
                    && database.PlanItems.Any(item => item.Id == version.PlanItemId && item.PatientId != patientId)),
                Cancellation),
            await database.Accounts.CountAsync(entity => entity.PatientId == patientId, Cancellation),
            await database.ShoppingItems.CountAsync(entity => entity.PatientId == patientId, Cancellation),
            await database.AgentActions.CountAsync(entity => entity.PatientId == patientId, Cancellation),
            await database.PendingActions.CountAsync(entity => entity.PatientId == patientId, Cancellation),
            await database.Reports.CountAsync(entity => entity.PatientId == patientId, Cancellation),
            // Sem PatientId: contam também os links órfãos.
            await database.ReportLinks.CountAsync(
                link => !database.Reports.Any(
                    report => report.Id == link.ReportId && report.PatientId != patientId),
                Cancellation),
        ]);
        return counts;
    }
}
