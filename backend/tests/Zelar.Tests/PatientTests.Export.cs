using System.Net;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using Zelar.Api.Modules.Team;

namespace Zelar.Tests;

/// <summary>A exportação dos dados do paciente.</summary>
public sealed partial class PatientTests
{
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
                "accounts", "assistantActions", "audit", "careSignals", "consents", "conversation", "emergencies", "exportedAt", "handoffs",
                "invitations", "members", "memory", "notices", "photos", "plan", "planChangesSeen", "profile",
                "proposals", "questions", "records", "reports",
                "shiftRequests",
                "shifts", "shiftSeries", "supplies",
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
}
