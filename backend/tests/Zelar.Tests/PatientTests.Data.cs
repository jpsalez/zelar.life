using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Zelar.Api.Common;
using Zelar.Api.Data;
using Zelar.Api.Jobs;
using Zelar.Api.Modules.Handoff;
using Zelar.Api.Modules.Patients;
using Zelar.Api.Modules.Plan;
using Zelar.Api.Modules.Shifts;
using Zelar.Api.Modules.Team;

namespace Zelar.Tests;

public sealed partial class PatientTests
{
    [Theory]
    [InlineData("Maria Aparecida da Silva")]
    [InlineData("dona maria")]
    [InlineData("")]
    public async Task C9_5_Nome_errado(string typed)
    {
        var (owner, _) = await SignUpAsync();
        var patientId = await CreatePatientAsync(owner);

        var response = await RequestDeletionAsync(owner, patientId, typed);

        var problem = await AssertErrorAsync(response, HttpStatusCode.BadRequest, "validation");
        Assert.True(problem.GetProperty("errors").TryGetProperty("confirmation", out _));
        Assert.Null(Assert.Single((await GetAsync(owner, "/api/v1/patients")).AsArray())!["deleteAt"]);
    }

    [Fact]
    public async Task C9_5_Desfaz()
    {
        var email = $"{Guid.NewGuid():N}@exemplo.com";
        var (owner, _) = await SignUpAsync(email);
        var patientId = await CreatePatientAsync(owner);
        var requestedAt = _clock.Now;

        var first = await ReadAsync(await RequestDeletionAsync(owner, patientId, " Dona Maria "));
        _clock.Now += TimeSpan.FromDays(6);
        await SignInAsync(owner, email);
        var repeated = await ReadAsync(await RequestDeletionAsync(owner, patientId));

        Assert.Equal(requestedAt.AddDays(7), first["deleteAt"]!.GetValue<DateTimeOffset>());
        Assert.Equal(first.ToJsonString(), repeated.ToJsonString());
        var item = Assert.Single((await GetAsync(owner, "/api/v1/patients")).AsArray())!;
        Assert.Equal(requestedAt.AddDays(7), item["deleteAt"]!.GetValue<DateTimeOffset>());
        // Durante o prazo nada é bloqueado.
        var version = (await GetAsync(owner, Route(patientId, "profile")))["version"]!;
        await ReadAsync(await PatchProfileAsync(owner, patientId, version, """{"mobility": "Usa andador"}"""));

        for (var attempt = 0; attempt < 2; attempt++)
        {
            var undone = await owner.DeleteAsync(Route(patientId, "deletion"), Cancellation);
            Assert.Equal(HttpStatusCode.NoContent, undone.StatusCode);
        }

        _clock.Now += TimeSpan.FromDays(30);
        await RunJobsAsync();
        await SignInAsync(owner, email);
        Assert.Null(Assert.Single((await GetAsync(owner, "/api/v1/patients")).AsArray())!["deleteAt"]);
        await UsingDatabaseAsync(async database => Assert.Equal(
            ["cancel_deletion", "request_deletion"],
            await database.AuditEntries
                .Where(entry => entry.PatientId == patientId && entry.Action.EndsWith("deletion"))
                .Select(entry => entry.Action)
                .Order()
                .ToListAsync(Cancellation)));
    }

    [Fact]
    public async Task C9_5_Apaga_apos_7_dias()
    {
        var email = $"{Guid.NewGuid():N}@exemplo.com";
        var (owner, ownerId) = await SignUpAsync(email);
        var patientId = await CreatePatientAsync(owner);
        var otherId = await CreatePatientAsync(owner);
        foreach (var id in new[] { patientId, otherId })
        {
            await InviteAsync(owner, id);
            await AddPlanRowsAsync(owner, id);
            var itemId = (await AddItemAsync(owner, id, "medications", NewMedication()))["id"]!.GetValue<Guid>();
            await AddRecordAsync(id, ownerId, itemId, new(2030, 1, 1), null, _clock.Now);
            var version = (await GetAsync(owner, Route(id, "profile")))["version"]!;
            await ReadAsync(await PatchProfileAsync(
                owner, id, version, """{"coverage": [{"days": [1], "from": "08:00", "to": "12:00"}]}"""));
        }

        await ReadAsync(await RequestDeletionAsync(owner, patientId));
        var otherRows = await CountRowsAsync(otherId);
        _clock.Now += TimeSpan.FromDays(7) - TimeSpan.FromSeconds(1);
        await RunJobsAsync();
        Assert.All(await CountRowsAsync(patientId), count => Assert.True(count > 0));

        _clock.Now += TimeSpan.FromSeconds(1);
        await SignInAsync(owner, email);
        await AssertErrorAsync(
            await owner.DeleteAsync(Route(patientId, "deletion"), Cancellation),
            HttpStatusCode.Conflict, "deletion_due");
        await Task.WhenAll(RunJobsAsync(), RunJobsAsync());
        await RunJobsAsync();

        Assert.All(await CountRowsAsync(patientId), count => Assert.Equal(0, count));
        Assert.Equal(otherRows, await CountRowsAsync(otherId));
        await UsingDatabaseAsync(async database =>
            Assert.True(await database.Users.AnyAsync(user => user.Id == ownerId, Cancellation)));
        await AssertErrorAsync(
            await owner.GetAsync(Route(patientId, "profile"), Cancellation), HttpStatusCode.NotFound, "not_found");
        Assert.Single((await GetAsync(owner, "/api/v1/patients")).AsArray());
    }

    /// <summary>O expurgo apaga só a linha do paciente: o resto precisa ir junto, em qualquer módulo.</summary>
    [Fact]
    public async Task R24_Every_table_with_patient_data_is_deleted_with_the_patient()
    {
        await UsingDatabaseAsync(database =>
        {
            var tables = database.Model.GetEntityTypes()
                .Where(entity => entity.FindProperty("PatientId") is not null);
            Assert.All(tables, entity => Assert.Contains(
                entity.GetForeignKeys(),
                key => key.PrincipalEntityType.ClrType == typeof(Patient)
                    && key.DeleteBehavior == DeleteBehavior.Cascade));
            return Task.CompletedTask;
        });
    }

    [Fact]
    public async Task Purge_waits_for_an_undo_in_progress_and_keeps_the_patient()
    {
        var (owner, _) = await SignUpAsync();
        var patientId = await CreatePatientAsync(owner);
        await ReadAsync(await RequestDeletionAsync(owner, patientId));
        _clock.Now += TimeSpan.FromDays(7);
        await using var scope = _api.Services.CreateAsyncScope();
        var database = scope.ServiceProvider.GetRequiredService<ZelarDbContext>();
        await using var transaction = await database.Database.BeginTransactionAsync(Cancellation);
        var patient = await PatientEndpoints.LockPatientAsync(database, patientId, Cancellation);
        patient.DeleteAt = null;
        await database.SaveChangesAsync(Cancellation);

        var purge = RunJobsAsync();
        await WaitForBlockedDeleteAsync(purge);
        Assert.False(purge.IsCompleted);
        await transaction.CommitAsync(Cancellation);
        await purge;

        Assert.All((await CountRowsAsync(patientId)).Take(2), count => Assert.True(count > 0));
    }

    [Fact]
    public async Task Locking_a_patient_already_purged_responds_not_found()
    {
        await UsingDatabaseAsync(async database =>
        {
            var error = await Assert.ThrowsAsync<ApiError>(
                () => PatientEndpoints.LockPatientAsync(database, Guid.NewGuid(), Cancellation));
            Assert.Equal("not_found", error.Code);
        });
    }

    [Fact]
    public async Task Export_has_the_patient_data_without_secrets_or_other_patients_and_is_audited()
    {
        var email = $"{Guid.NewGuid():N}@exemplo.com";
        var (owner, ownerId) = await SignUpAsync(email);
        var patientId = await CreatePatientAsync(owner);
        var otherId = await CreatePatientAsync(owner);
        await InviteAsync(owner, otherId, "outro@exemplo.com");
        var code = (await InviteAsync(owner, patientId, "joana@exemplo.com"))["code"]!.GetValue<string>();
        var (_, removedId) = await SignUpAsync();
        await AddMemberAsync(removedId, patientId, Role.Caregiver, removedAt: _clock.Now);
        await InviteAsync(owner, patientId, "saiu@exemplo.com");
        await UsingDatabaseAsync(async database =>
        {
            var accepted = await database.Invitations.SingleAsync(
                invitation => invitation.PatientId == patientId && invitation.Contact == "saiu@exemplo.com",
                Cancellation);
            accepted.AcceptedAt = _clock.Now;
            accepted.AcceptedByUserId = removedId;
            await database.SaveChangesAsync(Cancellation);
        });
        await owner.PostAsync(Route(patientId, "consent/revoke"), null, Cancellation);
        await AddRecordAsync(patientId, ownerId, null, new(2030, 1, 1), null, _clock.Now, duplicate: true);
        await UsingDatabaseAsync(database => database.CareRecords
            .Where(record => record.PatientId == patientId)
            .ExecuteUpdateAsync(
                set => set
                    .SetProperty(record => record.DeletedAt, _clock.Now)
                    .SetProperty(record => record.DeletedByUserId, removedId),
                Cancellation));

        var response = await owner.GetAsync(Route(patientId, "export"), Cancellation);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("attachment", response.Content.Headers.ContentDisposition!.DispositionType);
        var text = await response.Content.ReadAsStringAsync(Cancellation);
        var export = JsonNode.Parse(text)!;
        Assert.Equal(
            [
                "audit", "careSignals", "consents", "conversation", "emergencies", "exportedAt", "handoffs",
                "invitations", "members", "memory", "notices", "photos", "plan", "planChangesSeen", "profile", "questions", "records", "shiftRequests",
                "shifts", "shiftSeries",
            ],
            export.AsObject().Select(field => field.Key).Order());
        Assert.Equal("Dona Maria", export["profile"]!["nickname"]!.GetValue<string>());
        var exported = Assert.Single(export["records"]!.AsArray())!;
        Assert.Equal("Carla", exported["record"]!["by"]!["name"]!.GetValue<string>());
        Assert.NotNull(exported["record"]!["deletedAt"]);
        Assert.Equal("Losartana 50 mg", exported["title"]!.GetValue<string>());
        Assert.Equal("medication", exported["type"]!.GetValue<string>());
        Assert.True(exported["isDuplicate"]!.GetValue<bool>());
        var removedName = export["members"]!.AsArray()
            .Single(member => member!["removedAt"] is not null)!["name"]!.GetValue<string>();
        Assert.Equal(removedName, exported["deletedBy"]!.GetValue<string>());
        Assert.NotNull(Assert.Single(export["consents"]!.AsArray())!["revokedAt"]);
        Assert.Equal(2, export["members"]!.AsArray().Count);
        Assert.Single(export["members"]!.AsArray(), member => member!["phone"] is null);
        Assert.Equal(
            ["joana@exemplo.com", null],
            export["invitations"]!.AsArray().Select(invitation => invitation!["contact"]?.GetValue<string>()).Order().Reverse());
        Assert.Equal("export", export["audit"]![0]!["action"]!.GetValue<string>());
        Assert.Equal(ownerId, export["audit"]![0]!["actorUserId"]!.GetValue<Guid>());
        await UsingDatabaseAsync(async database =>
        {
            var passwordHash = (await database.Users.SingleAsync(user => user.Id == ownerId, Cancellation)).PasswordHash;
            var codeHash = (await database.Invitations.SingleAsync(
                invitation => invitation.PatientId == patientId && invitation.Contact == "joana@exemplo.com",
                Cancellation)).CodeHash;
            string[] secrets =
                [passwordHash, codeHash, code, otherId.ToString(), "outro@exemplo.com", "saiu@exemplo.com", email];
            foreach (var secret in secrets)
            {
                // O JSON escapa caracteres como "+", comuns em base64.
                Assert.DoesNotContain(JsonEncodedText.Encode(secret).ToString(), text);
            }

            Assert.Single(await database.AuditEntries
                .Where(entry => entry.PatientId == patientId && entry.Action == "export")
                .ToListAsync(Cancellation));
        });
    }

    private static Task<HttpResponseMessage> RequestDeletionAsync(
        HttpClient client, Guid patientId, string confirmation = "Dona Maria") =>
        client.PostAsJsonAsync(Route(patientId, "deletion"), new { confirmation }, Cancellation);

    private Task RunJobsAsync() =>
        ActivatorUtilities.CreateInstance<ScheduledJobs>(_api.Services).RunAsync(Cancellation);

    /// <summary>Espera o banco mostrar o expurgo parado na trava.</summary>
    private Task WaitForBlockedDeleteAsync(Task purge) =>
        UsingDatabaseAsync(async database =>
        {
            while (!purge.IsCompleted && !await database.Database
                .SqlQuery<bool>($"""
                    SELECT EXISTS (
                        SELECT 1 FROM pg_stat_activity
                        WHERE datname = current_database() AND wait_event_type = 'Lock' AND query LIKE 'DELETE%'
                    ) AS "Value"
                    """)
                .SingleAsync(Cancellation))
            {
                await Task.Yield();
            }
        });

    private async Task AddPlanRowsAsync(HttpClient client, Guid patientId)
    {
        await AddItemAsync(client, patientId, "medications", NewMedication());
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
            await database.SaveChangesAsync(Cancellation);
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
            // Sem PatientId: contam também as linhas órfãs.
            await database.HandoffAcks.CountAsync(
                ack => !database.Handoffs.Any(
                    handoff => handoff.Id == ack.HandoffId && handoff.PatientId != patientId),
                Cancellation),
            await database.PlanChangesSeen.CountAsync(
                seen => !database.PlanItemVersions.Any(version => version.Id == seen.PlanItemVersionId
                    && database.PlanItems.Any(item => item.Id == version.PlanItemId && item.PatientId != patientId)),
                Cancellation),
        ]);
        return counts;
    }
}
