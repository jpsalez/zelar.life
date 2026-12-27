using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Zelar.Api.Common;
using Zelar.Api.Modules.Team;

namespace Zelar.Tests;

public sealed partial class PatientTests
{
    [Theory]
    [InlineData(Permission.View, Role.Responsible, Role.Caregiver, Role.Family)]
    [InlineData(Permission.Edit, Role.Responsible)]
    [InlineData(Permission.ViewFullSchedule, Role.Responsible, Role.Family)]
    [InlineData(Permission.ExportShifts, Role.Responsible)]
    [InlineData(Permission.RecordCare, Role.Responsible, Role.Caregiver, Role.Family)]
    [InlineData(Permission.VolunteerForShift, Role.Responsible, Role.Caregiver, Role.Family)]
    [InlineData(Permission.UseAssistant, Role.Responsible, Role.Caregiver, Role.Family)]
    [InlineData(Permission.TriggerEmergency, Role.Responsible, Role.Caregiver, Role.Family)]
    [InlineData(Permission.GenerateReport, Role.Responsible, Role.Family)]
    [InlineData(Permission.ManageData, Role.Responsible)]
    public async Task C1_3_Cada_permissao_vale_so_para_os_papeis_da_tabela(
        Permission permission, params Role[] allowed)
    {
        var (owner, _) = await SignUpAsync();
        var patientId = await CreatePatientAsync(owner);

        foreach (var role in Enum.GetValues<Role>())
        {
            var (_, userId) = await SignUpAsync();
            await AddMemberAsync(userId, patientId, role);

            await UsingDatabaseAsync(async database =>
            {
                var check = () => PatientAccess.RequireAsync(database, userId, patientId, permission, Cancellation);
                if (allowed.Contains(role))
                {
                    await check();
                }
                else
                {
                    await AssertRefusedAsync(check, "forbidden");
                }
            });
        }
    }

    [Fact]
    public async Task C1_3_Papeis_acumulados_somam()
    {
        var (owner, _) = await SignUpAsync();
        var patientId = await CreatePatientAsync(owner);
        var (_, userId) = await SignUpAsync();
        await AddMemberAsync(userId, patientId, Role.Caregiver);
        await ChangeMembershipAsync(userId, membership => membership.Roles = [Role.Caregiver, Role.Family]);

        await UsingDatabaseAsync(async database =>
        {
            foreach (var permission in new[] { Permission.VolunteerForShift, Permission.ViewFullSchedule })
            {
                await PatientAccess.RequireAsync(database, userId, patientId, permission, Cancellation);
            }

            await AssertRefusedAsync(
                () => PatientAccess.RequireAsync(database, userId, patientId, Permission.Edit, Cancellation),
                "forbidden");
        });
    }

    [Fact]
    public async Task C1_7_Quem_nao_e_membro_ou_foi_removido_nao_tem_nenhuma_permissao()
    {
        var (owner, _) = await SignUpAsync();
        var patientId = await CreatePatientAsync(owner);
        var (_, strangerId) = await SignUpAsync();
        var (_, removedId) = await SignUpAsync();
        await AddMemberAsync(removedId, patientId, Role.Responsible, removedAt: _clock.Now);

        await UsingDatabaseAsync(async database =>
        {
            foreach (var userId in new[] { strangerId, removedId })
            {
                foreach (var permission in Enum.GetValues<Permission>())
                {
                    await AssertRefusedAsync(
                        () => PatientAccess.RequireAsync(database, userId, patientId, permission, Cancellation),
                        "not_found");
                }
            }
        });
    }

    [Theory]
    [InlineData(false, "forbidden")]
    [InlineData(true, "not_found")]
    public async Task Checking_again_in_the_same_context_sees_changes_made_meanwhile(bool removed, string code)
    {
        var (client, userId) = await SignUpAsync();
        var patientId = await CreatePatientAsync(client);

        await UsingDatabaseAsync(async database =>
        {
            var check = () => PatientAccess.RequireAsync(database, userId, patientId, Permission.Edit, Cancellation);
            await check();

            await ChangeMembershipAsync(userId, membership =>
            {
                membership.Roles = [Role.Family];
                membership.RemovedAt = removed ? _clock.Now : null;
            });

            await AssertRefusedAsync(check, code);
        });
    }

    [Theory]
    [InlineData(true, null)]
    [InlineData(false, "ai_consent_required")]
    public async Task C1_6_IA_depende_do_consentimento_dela(bool aiProcessing, string? refusal)
    {
        var (client, _) = await SignUpAsync();
        var patientId = await CreatePatientAsync(client);
        await ReadAsync(await client.PatchAsJsonAsync(
            Route(patientId, "consent"), new { aiProcessing, photos = true }, Cancellation));

        await UsingDatabaseAsync(async database =>
        {
            await PatientAccess.RequireConsentAsync(database, patientId, Cancellation);
            await AssertConsentAsync(
                () => PatientAccess.RequireAiConsentAsync(database, patientId, Cancellation), refusal);
        });
    }

    [Fact]
    public async Task C1_5_Consentimento_revogado_recusa_registro_e_IA()
    {
        var (client, _) = await SignUpAsync();
        var patientId = await CreatePatientAsync(client);
        await client.PostAsync($"{Route(patientId, "consent")}/revoke", null, Cancellation);

        await UsingDatabaseAsync(async database =>
        {
            Func<Task>[] checks =
            [
                () => PatientAccess.RequireConsentAsync(database, patientId, Cancellation),
                () => PatientAccess.RequireAiConsentAsync(database, patientId, Cancellation),
            ];
            foreach (var check in checks)
            {
                await AssertRefusedAsync(check, "consent_required");
            }
        });
    }

    [Fact]
    public async Task Members_lists_only_active_ones_with_their_roles()
    {
        var (owner, ownerId) = await SignUpAsync();
        var patientId = await CreatePatientAsync(owner);
        var (client, userId) = await SignUpAsync();
        await AddMemberAsync(userId, patientId, Role.Caregiver);
        var (_, removedId) = await SignUpAsync();
        await AddMemberAsync(removedId, patientId, Role.Family, removedAt: _clock.Now);

        var members = (await GetAsync(client, Route(patientId, "members"))).AsArray();

        Assert.Equal(
            [ownerId, userId], members.Select(member => member!["id"]!.GetValue<Guid>()).Order());
        var me = members.Single(member => member!["isYou"]!.GetValue<bool>())!;
        Assert.Equal(userId, me["id"]!.GetValue<Guid>());
        Assert.Equal("Carla", me["name"]!.GetValue<string>());
        Assert.Equal("Outro", me["relation"]!.GetValue<string>());
        Assert.Equal("11912345678", me["phone"]!.GetValue<string>());
        Assert.Equal("""["caregiver"]""", me["roles"]!.ToJsonString());
    }

    private Task ChangeMembershipAsync(Guid userId, Action<Membership> change) =>
        UsingDatabaseAsync(async database =>
        {
            change(await database.Memberships.SingleAsync(entity => entity.UserId == userId, Cancellation));
            await database.SaveChangesAsync(Cancellation);
        });

    private static async Task AssertRefusedAsync(Func<Task> check, string code) =>
        Assert.Equal(code, (await Assert.ThrowsAsync<ApiError>(check)).Code);

    private static Task AssertConsentAsync(Func<Task> check, string? refusal) =>
        refusal is null ? check() : AssertRefusedAsync(check, refusal);
}
