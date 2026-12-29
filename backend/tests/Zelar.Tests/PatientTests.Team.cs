using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Zelar.Api.Common;
using Zelar.Api.Data;
using Zelar.Api.Modules.Auth;
using Zelar.Api.Modules.Patients;
using Zelar.Api.Modules.Team;

namespace Zelar.Tests;

public sealed partial class PatientTests
{
    [Fact]
    public async Task R21_Preview_without_account_shows_no_health_data_or_contact()
    {
        var (owner, _) = await SignUpAsync();
        var patientId = await CreatePatientAsync(owner);
        var invitation = await InviteAsync(owner, patientId);
        using var anonymous = _api.CreateClient();

        var preview = await GetAsync(anonymous, InviteRoute(invitation));

        Assert.Equal(
            ["expiresAt", "invitedBy", "patientName", "roles", "status"],
            preview.AsObject().Select(field => field.Key).Order());
        Assert.Equal("Dona Maria", preview["patientName"]!.GetValue<string>());
        Assert.Equal("Carla", preview["invitedBy"]!.GetValue<string>());
        Assert.Equal("pending", preview["status"]!.GetValue<string>());
        await AssertErrorAsync(
            await anonymous.GetAsync("/api/v1/invitations/outro", Cancellation), HttpStatusCode.NotFound, "not_found");
        await AssertErrorAsync(
            await anonymous.PostAsync($"{InviteRoute(invitation)}/accept", null, Cancellation),
            HttpStatusCode.Unauthorized, "unauthenticated");
    }

    [Fact]
    public async Task Invitation_to_an_email_is_sent_with_the_current_link_and_to_a_phone_is_not()
    {
        var (owner, _) = await SignUpAsync();
        var patientId = await CreatePatientAsync(owner);

        var byPhone = await InviteAsync(owner, patientId);
        var byEmail = await InviteAsync(owner, patientId, "joana@exemplo.com");
        var resent = await ReadAsync(await ResendAsync(owner, patientId, byEmail));
        await SendQueuedEmailsAsync();

        Assert.False(byPhone["emailed"]!.GetValue<bool>());
        Assert.True(byEmail["emailed"]!.GetValue<bool>());
        Assert.True(resent["emailed"]!.GetValue<bool>());
        var sent = _emails.Messages.Where(message => message.Subject == "Convite para o Zelar").ToList();
        Assert.All(sent, message => Assert.Equal("joana@exemplo.com", message.To));
        Assert.Equal(2, sent.Count);
        Assert.Contains($"/convite/{resent["code"]}\n", sent[^1].Body);
    }

    [Fact]
    public async Task Repeated_creation_does_not_email_the_invitation_again()
    {
        var (owner, _) = await SignUpAsync();
        var patientId = await CreatePatientAsync(owner);
        var body = NewInvitation("joana@exemplo.com");
        body["id"] = Guid.CreateVersion7();

        await ReadAsync(await owner.PostAsJsonAsync(Route(patientId, "invitations"), body, Cancellation));
        var again = await ReadAsync(await owner.PostAsJsonAsync(Route(patientId, "invitations"), body, Cancellation));
        await SendQueuedEmailsAsync();

        Assert.False(again["emailed"]!.GetValue<bool>());
        Assert.Single(_emails.Messages, message => message.To == "joana@exemplo.com");
    }

    [Theory]
    [InlineData("Ganhe em golpe.com")]
    [InlineData("Veja http://golpe")]
    [InlineData("Dona\nMaria")]
    public async Task Invitation_with_a_link_in_the_name_is_not_emailed(string nickname)
    {
        var (owner, _) = await SignUpAsync();
        var patientId = await CreatePatientAsync(owner);
        await SetNicknameAsync(patientId, nickname);

        var invitation = await InviteAsync(owner, patientId, "joana@exemplo.com");

        Assert.False(invitation["emailed"]!.GetValue<bool>());
        Assert.NotEmpty(Text(invitation, "code"));
    }

    [Fact]
    public async Task After_twenty_invitations_in_a_day_the_link_is_still_given_but_not_emailed()
    {
        var (owner, _) = await SignUpAsync();
        var patientId = await CreatePatientAsync(owner);
        var invitation = await InviteAsync(owner, patientId, "joana@exemplo.com");
        for (var resends = 0; resends < 19; resends++)
        {
            Assert.True((await ReadAsync(await ResendAsync(owner, patientId, invitation)))["emailed"]!.GetValue<bool>());
        }

        var refused = await ReadAsync(await ResendAsync(owner, patientId, invitation));

        Assert.False(refused["emailed"]!.GetValue<bool>());
        Assert.NotEmpty(Text(refused, "code"));
        _clock.Now = _clock.Now.AddDays(1).AddSeconds(1);
        await SignInAsync(owner, _accounts[^1].Email);
        Assert.True((await ReadAsync(await ResendAsync(owner, patientId, invitation)))["emailed"]!.GetValue<bool>());
    }

    [Fact]
    public async Task Code_is_stored_only_as_hash_and_listed_invitations_do_not_carry_it()
    {
        var (owner, _) = await SignUpAsync();
        var patientId = await CreatePatientAsync(owner);
        var invitation = await InviteAsync(owner, patientId, " Joana@Exemplo.com ");
        var code = invitation["code"]!.GetValue<string>();

        var listed = Assert.Single((await GetAsync(owner, Route(patientId, "invitations"))).AsArray())!;

        Assert.True(code.Length >= 43);
        Assert.Null(listed["code"]);
        Assert.Equal("joana@exemplo.com", listed["contact"]!.GetValue<string>());
        Assert.False(listed["expired"]!.GetValue<bool>());
        await UsingDatabaseAsync(async database =>
        {
            var stored = await database.Invitations.SingleAsync(entity => entity.PatientId == patientId, Cancellation);
            Assert.NotEqual(code, stored.CodeHash);
            var audit = await database.AuditEntries.Where(entry => entry.PatientId == patientId)
                .ToListAsync(Cancellation);
            Assert.DoesNotContain(audit, entry => entry.After?.Contains(code) == true);
        });
    }

    [Theory]
    [InlineData("""{"contact": "12345"}""", "contact")]
    [InlineData("""{"contact": "sem-arroba"}""", "contact")]
    [InlineData("""{"roles": []}""", "roles")]
    [InlineData("""{"name": " "}""", "name")]
    public async Task Invalid_invitation_is_refused(string changes, string field)
    {
        var (owner, _) = await SignUpAsync();
        var patientId = await CreatePatientAsync(owner);
        var body = NewInvitation();
        foreach (var (name, value) in JsonNode.Parse(changes)!.AsObject())
        {
            body[name] = value!.DeepClone();
        }

        var response = await owner.PostAsJsonAsync(Route(patientId, "invitations"), body, Cancellation);

        var problem = await AssertErrorAsync(response, HttpStatusCode.BadRequest, "validation");
        Assert.True(problem.GetProperty("errors").TryGetProperty(field, out _));
    }

    [Fact]
    public async Task C1_4_Uso_unico()
    {
        var (owner, _) = await SignUpAsync();
        var patientId = await CreatePatientAsync(owner);
        var invitation = await InviteAsync(owner, patientId);
        var (first, _) = await SignUpAsync();
        var (second, _) = await SignUpAsync();

        var item = await ReadAsync(await AcceptAsync(first, invitation));
        var repeated = await ReadAsync(await AcceptAsync(first, invitation));

        Assert.Equal("""["caregiver"]""", item["roles"]!.ToJsonString());
        Assert.Equal(item.ToJsonString(), repeated.ToJsonString());
        await AssertErrorAsync(await AcceptAsync(second, invitation), HttpStatusCode.Conflict, "invitation_invalid");
        Assert.Empty((await GetAsync(second, "/api/v1/patients")).AsArray());
        Assert.Equal("used", (await GetAsync(second, InviteRoute(invitation)))["status"]!.GetValue<string>());
        Assert.Empty((await GetAsync(owner, Route(patientId, "invitations"))).AsArray());
    }

    [Fact]
    public async Task C1_4_Vence_em_7_dias()
    {
        var email = $"{Guid.NewGuid():N}@exemplo.com";
        var (owner, _) = await SignUpAsync(email);
        var patientId = await CreatePatientAsync(owner);
        var invitation = await InviteAsync(owner, patientId);
        _clock.Now += TimeSpan.FromDays(7);
        await SignInAsync(owner, email);
        var (guest, _) = await SignUpAsync();

        await AssertErrorAsync(await AcceptAsync(guest, invitation), HttpStatusCode.Conflict, "invitation_invalid");
        Assert.Equal("expired", (await GetAsync(guest, InviteRoute(invitation)))["status"]!.GetValue<string>());
        var listed = Assert.Single((await GetAsync(owner, Route(patientId, "invitations"))).AsArray())!;
        Assert.True(listed["expired"]!.GetValue<bool>());

        var resent = await ReadAsync(await ResendAsync(owner, patientId, invitation));

        Assert.Equal(_clock.Now.AddDays(7), resent["expiresAt"]!.GetValue<DateTimeOffset>());
        Assert.Equal(HttpStatusCode.NotFound, (await guest.GetAsync(InviteRoute(invitation), Cancellation)).StatusCode);
        await ReadAsync(await AcceptAsync(guest, resent));
    }

    [Fact]
    public async Task C1_4_Outra_conta_aceita()
    {
        var (owner, _) = await SignUpAsync();
        var patientId = await CreatePatientAsync(owner);
        var invitation = await InviteAsync(owner, patientId, "joana@exemplo.com");
        var (other, otherId) = await SignUpAsync();

        await ReadAsync(await AcceptAsync(other, invitation));

        var members = (await GetAsync(other, Route(patientId, "members"))).AsArray();
        Assert.Contains(members, member => member!["id"]!.GetValue<Guid>() == otherId);
    }

    [Fact]
    public async Task Sign_up_with_the_code_joins_the_care()
    {
        var (owner, _) = await SignUpAsync();
        var patientId = await CreatePatientAsync(owner);
        var code = (await InviteAsync(owner, patientId))["code"]!.GetValue<string>();
        using var guest = _api.CreateClient();

        var response = await guest.PostAsJsonAsync(
            "/api/v1/auth/sign-up", NewAccount(inviteCode: code), Cancellation);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Authorize(guest, await response.Content.ReadFromJsonAsync<Session>(Cancellation));
        Assert.Single((await GetAsync(guest, "/api/v1/patients")).AsArray());
    }

    [Fact]
    public async Task Sign_up_with_an_invalid_code_creates_no_account()
    {
        var email = $"{Guid.NewGuid():N}@exemplo.com";
        using var guest = _api.CreateClient();

        var response = await guest.PostAsJsonAsync(
            "/api/v1/auth/sign-up", NewAccount(email, "inexistente"), Cancellation);

        await AssertErrorAsync(response, HttpStatusCode.Conflict, "invitation_invalid");
        await UsingDatabaseAsync(async database => Assert.False(
            await database.Users.AnyAsync(user => user.Email == email, Cancellation)));
    }

    [Fact]
    public async Task C1_4_Aceite_simultaneo_so_uma_conta_entra()
    {
        var (owner, _) = await SignUpAsync();
        var patientId = await CreatePatientAsync(owner);
        var invitation = await InviteAsync(owner, patientId);
        var (first, _) = await SignUpAsync();
        var (second, _) = await SignUpAsync();

        var responses = await RaceAsync(
            patientId, () => AcceptAsync(first, invitation), () => AcceptAsync(second, invitation));

        Assert.Equal(
            [HttpStatusCode.OK, HttpStatusCode.Conflict], responses.Select(response => response.StatusCode).Order());
        Assert.Equal(2, (await GetAsync(owner, Route(patientId, "members"))).AsArray().Count);
    }

    [Fact]
    public async Task R19_Canceled_invitation_does_not_come_back()
    {
        var (owner, _) = await SignUpAsync();
        var patientId = await CreatePatientAsync(owner);
        var invitation = await InviteAsync(owner, patientId);
        var route = Route(patientId, $"invitations/{invitation["id"]}");

        for (var attempt = 0; attempt < 2; attempt++)
        {
            Assert.Equal(HttpStatusCode.NoContent, (await owner.DeleteAsync(route, Cancellation)).StatusCode);
        }

        await AssertErrorAsync(
            await ResendAsync(owner, patientId, invitation), HttpStatusCode.Conflict, "invitation_invalid");
        await AssertErrorAsync(await AcceptAsync(owner, invitation), HttpStatusCode.Conflict, "invitation_invalid");
        Assert.Equal("canceled", (await GetAsync(owner, InviteRoute(invitation)))["status"]!.GetValue<string>());
        await InviteAsync(owner, patientId);
    }

    [Fact]
    public async Task R19_One_open_invitation_per_contact_and_expired_one_is_replaced()
    {
        var email = $"{Guid.NewGuid():N}@exemplo.com";
        var (owner, _) = await SignUpAsync(email);
        var patientId = await CreatePatientAsync(owner);
        var old = await InviteAsync(owner, patientId);

        await AssertErrorAsync(
            await owner.PostAsJsonAsync(Route(patientId, "invitations"), NewInvitation(), Cancellation),
            HttpStatusCode.Conflict, "invitation_exists");
        _clock.Now += TimeSpan.FromDays(7);
        await SignInAsync(owner, email);
        await InviteAsync(owner, patientId);

        Assert.Single((await GetAsync(owner, Route(patientId, "invitations"))).AsArray());
        Assert.Equal("canceled", (await GetAsync(owner, InviteRoute(old)))["status"]!.GetValue<string>());
    }

    [Fact]
    public async Task R22_Declined_invitation_is_closed()
    {
        var (owner, _) = await SignUpAsync();
        var patientId = await CreatePatientAsync(owner);
        var invitation = await InviteAsync(owner, patientId);
        var (guest, _) = await SignUpAsync();

        for (var attempt = 0; attempt < 2; attempt++)
        {
            var declined = await guest.PostAsJsonAsync(
                $"{InviteRoute(invitation)}/decline", new { note = "Não posso." }, Cancellation);
            Assert.Equal(HttpStatusCode.NoContent, declined.StatusCode);
        }

        await AssertErrorAsync(await AcceptAsync(guest, invitation), HttpStatusCode.Conflict, "invitation_invalid");
        Assert.Equal("declined", (await GetAsync(guest, InviteRoute(invitation)))["status"]!.GetValue<string>());
        Assert.Empty((await GetAsync(owner, Route(patientId, "invitations"))).AsArray());
    }

    [Fact]
    public async Task Inviting_who_is_already_a_member_is_refused()
    {
        var (owner, _) = await SignUpAsync();
        var patientId = await CreatePatientAsync(owner);

        var response = await owner.PostAsJsonAsync(
            Route(patientId, "invitations"), NewInvitation("(11) 91234-5678"), Cancellation);

        await AssertErrorAsync(response, HttpStatusCode.Conflict, "already_member");
    }

    [Fact]
    public async Task R20_Active_member_is_refused_and_the_invitation_stays_pending()
    {
        var (owner, _) = await SignUpAsync();
        var patientId = await CreatePatientAsync(owner);
        var (client, userId) = await SignUpAsync();
        await AddMemberAsync(userId, patientId, Role.Family);
        var invitation = await InviteAsync(owner, patientId);

        await AssertErrorAsync(await AcceptAsync(client, invitation), HttpStatusCode.Conflict, "already_member");

        var item = Assert.Single((await GetAsync(client, "/api/v1/patients")).AsArray())!;
        Assert.Equal("""["caregiver","family"]""", item["roles"]!.ToJsonString());
        Assert.Equal("pending", (await GetAsync(client, InviteRoute(invitation)))["status"]!.GetValue<string>());
    }

    [Fact]
    public async Task R20_Removed_member_comes_back_only_with_the_new_roles()
    {
        var (owner, _) = await SignUpAsync();
        var patientId = await CreatePatientAsync(owner);
        var (client, userId) = await SignUpAsync();
        await AddMemberAsync(userId, patientId, Role.Family);
        await owner.DeleteAsync(Route(patientId, $"members/{userId}"), Cancellation);
        _clock.Now = _clock.Now.AddSeconds(1);

        var back = await ReadAsync(await AcceptAsync(client, await InviteAsync(owner, patientId)));

        Assert.Equal("""["caregiver"]""", back["roles"]!.ToJsonString());
    }

    [Fact]
    public async Task C1_3_Rebaixado_nao_recupera_o_papel_por_convite_antigo()
    {
        var (owner, _) = await SignUpAsync();
        var patientId = await CreatePatientAsync(owner);
        var (client, userId) = await SignUpAsync();
        await AddMemberAsync(userId, patientId, Role.Responsible);
        var old = await InviteResponsibleAsync(owner, patientId);
        Assert.True((await ChangeRolesAsync(owner, patientId, userId, "family")).IsSuccessStatusCode);

        await AssertErrorAsync(await AcceptAsync(client, old), HttpStatusCode.Conflict, "already_member");

        var item = Assert.Single((await GetAsync(client, "/api/v1/patients")).AsArray())!;
        Assert.Equal("""["caregiver","family"]""", item["roles"]!.ToJsonString());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task C1_7_So_convite_enviado_depois_da_saida_readmite(bool leaves)
    {
        var (owner, _) = await SignUpAsync();
        var patientId = await CreatePatientAsync(owner);
        var (client, userId) = await SignUpAsync();
        var accepted = await InviteAsync(owner, patientId);
        var pending = await InviteAsync(owner, patientId, "joana@exemplo.com");
        await ReadAsync(await AcceptAsync(client, accepted));
        _clock.Now = _clock.Now.AddSeconds(1);
        var response = leaves
            ? await client.PostAsync(Route(patientId, "leave"), null, Cancellation)
            : await owner.DeleteAsync(Route(patientId, $"members/{userId}"), Cancellation);
        Assert.True(response.IsSuccessStatusCode, response.StatusCode.ToString());

        await AssertErrorAsync(await AcceptAsync(client, pending), HttpStatusCode.Conflict, "invitation_invalid");

        _clock.Now = _clock.Now.AddSeconds(1);
        var resent = await ReadAsync(await ResendAsync(owner, patientId, pending));
        await ReadAsync(await AcceptAsync(client, resent));
    }

    [Fact]
    public async Task C1_7_Readmitido_com_papel_menor_nao_recupera_o_antigo()
    {
        var (owner, _) = await SignUpAsync();
        var patientId = await CreatePatientAsync(owner);
        var (client, userId) = await SignUpAsync();
        await AddMemberAsync(userId, patientId, Role.Responsible);
        var old = await InviteResponsibleAsync(owner, patientId);
        _clock.Now = _clock.Now.AddSeconds(1);
        await owner.DeleteAsync(Route(patientId, $"members/{userId}"), Cancellation);
        _clock.Now = _clock.Now.AddSeconds(1);
        await ReadAsync(await AcceptAsync(client, await InviteAsync(owner, patientId)));

        await AssertErrorAsync(await AcceptAsync(client, old), HttpStatusCode.Conflict, "invitation_invalid");

        var item = Assert.Single((await GetAsync(client, "/api/v1/patients")).AsArray())!;
        Assert.Equal("""["caregiver"]""", item["roles"]!.ToJsonString());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task C1_7_Removido_nao_le(bool leaves)
    {
        var (owner, _) = await SignUpAsync();
        var patientId = await CreatePatientAsync(owner);
        var (client, userId) = await SignUpAsync();
        await ReadAsync(await AcceptAsync(client, await InviteAsync(owner, patientId)));
        await GetAsync(client, Route(patientId, "profile"));

        var response = leaves
            ? await client.PostAsync(Route(patientId, "leave"), null, Cancellation)
            : await owner.DeleteAsync(Route(patientId, $"members/{userId}"), Cancellation);

        Assert.True(response.IsSuccessStatusCode, response.StatusCode.ToString());
        await AssertErrorAsync(
            await client.GetAsync(Route(patientId, "profile"), Cancellation), HttpStatusCode.NotFound, "not_found");
        Assert.Empty((await GetAsync(client, "/api/v1/patients")).AsArray());
        Assert.Single((await GetAsync(owner, Route(patientId, "members"))).AsArray());
    }

    [Fact]
    public async Task C1_2_Ultimo_responsavel_nao_sai_nem_e_rebaixado_sem_transferir()
    {
        var (owner, ownerId) = await SignUpAsync();
        var patientId = await CreatePatientAsync(owner);
        var (client, userId) = await SignUpAsync();
        await AddMemberAsync(userId, patientId, Role.Family);

        await AssertErrorAsync(
            await ChangeRolesAsync(owner, patientId, ownerId, "caregiver"),
            HttpStatusCode.Conflict, "last_responsible");
        await AssertErrorAsync(
            await owner.PostAsync(Route(patientId, "leave"), null, Cancellation),
            HttpStatusCode.Conflict, "last_responsible");
        await AssertErrorAsync(
            await owner.DeleteAsync(Route(patientId, $"members/{ownerId}"), Cancellation),
            HttpStatusCode.Conflict, "use_leave");

        Assert.True((await ChangeRolesAsync(owner, patientId, userId, "responsible", "family")).IsSuccessStatusCode);
        var left = await owner.PostAsync(Route(patientId, "leave"), null, Cancellation);

        Assert.Equal(HttpStatusCode.NoContent, left.StatusCode);
        var member = Assert.Single((await GetAsync(client, Route(patientId, "members"))).AsArray())!;
        Assert.Equal("""["responsible","caregiver","family"]""", member["roles"]!.ToJsonString());
    }

    [Theory]
    [InlineData("leave", HttpStatusCode.Conflict)]
    [InlineData("demote", HttpStatusCode.Conflict)]
    [InlineData("remove", HttpStatusCode.NotFound)]
    public async Task C1_2_Ultimo_responsavel_em_concorrencia(string action, HttpStatusCode refusal)
    {
        var (first, firstId) = await SignUpAsync();
        var patientId = await CreatePatientAsync(first);
        var (second, secondId) = await SignUpAsync();
        await AddMemberAsync(secondId, patientId, Role.Responsible);
        Task<HttpResponseMessage> Act(HttpClient client, Guid self, Guid other) => action switch
        {
            "leave" => client.PostAsync(Route(patientId, "leave"), null, Cancellation),
            "demote" => ChangeRolesAsync(client, patientId, self, "family"),
            _ => client.DeleteAsync(Route(patientId, $"members/{other}"), Cancellation),
        };

        var responses = await RaceAsync(
            patientId, () => Act(first, firstId, secondId), () => Act(second, secondId, firstId));

        Assert.Single(responses, response => response.IsSuccessStatusCode);
        Assert.Single(responses, response => response.StatusCode == refusal);
        await UsingDatabaseAsync(async database => Assert.Equal(
            1, await database.Memberships.CountAsync(
                entity => entity.PatientId == patientId && entity.RemovedAt == null
                    && entity.Roles.Contains(Role.Responsible),
                Cancellation)));
    }

    [Fact]
    public async Task Invitations_sent_by_who_stops_being_responsible_are_canceled()
    {
        var (owner, _) = await SignUpAsync();
        var patientId = await CreatePatientAsync(owner);
        var (client, userId) = await SignUpAsync();
        await AddMemberAsync(userId, patientId, Role.Responsible);
        var invitation = await InviteAsync(client, patientId);

        Assert.True((await ChangeRolesAsync(owner, patientId, userId, "family")).IsSuccessStatusCode);

        await AssertErrorAsync(await AcceptAsync(client, invitation), HttpStatusCode.Conflict, "invitation_invalid");
        await UsingDatabaseAsync(async database => Assert.True(await database.AuditEntries.AnyAsync(
            entry => entry.PatientId == patientId && entry.Action == "cancel", Cancellation)));
    }

    [Theory]
    [InlineData("PATCH", "profile")]
    [InlineData("POST", "consent")]
    [InlineData("PATCH", "consent")]
    [InlineData("POST", "consent/revoke")]
    [InlineData("POST", "invitations")]
    [InlineData("POST", "invitations/{id}/resend")]
    [InlineData("DELETE", "invitations/{id}")]
    [InlineData("PUT", "members/{userId}/roles")]
    [InlineData("DELETE", "members/{userId}")]
    public async Task Write_waiting_for_the_lock_sees_the_lost_role(string method, string resource)
    {
        var (owner, ownerId) = await SignUpAsync();
        var patientId = await CreatePatientAsync(owner);
        var (_, otherId) = await SignUpAsync();
        await AddMemberAsync(otherId, patientId, Role.Family);
        var request = new HttpRequestMessage(
            new HttpMethod(method), Route(
                patientId,
                resource.Replace("{userId}", otherId.ToString()).Replace("{id}", Guid.NewGuid().ToString())))
        {
            Content = resource switch
            {
                "consent" when method == "POST" => JsonContent.Create(NewPatient()["consent"]),
                "consent" => JsonContent.Create(new { aiProcessing = false, photos = false }),
                "profile" => JsonContent.Create(new { version = 1, mobility = "Usa andador" }),
                "invitations" => JsonContent.Create(NewInvitation()),
                _ => JsonContent.Create(new { roles = new[] { "caregiver" } }),
            },
        };

        var responses = await HoldLockAsync(
            patientId,
            database => database.Memberships
                .Where(entity => entity.UserId == ownerId)
                .ExecuteUpdateAsync(
                    set => set.SetProperty(entity => entity.Roles, new[] { Role.Family }), Cancellation),
            () => owner.SendAsync(request, Cancellation));

        await AssertErrorAsync(responses[0], HttpStatusCode.Forbidden, "forbidden");
    }

    private Task<HttpResponseMessage[]> RaceAsync(Guid patientId, params Func<Task<HttpResponseMessage>>[] requests) =>
        HoldLockAsync(patientId, _ => Task.CompletedTask, requests);

    /// <summary>Só solta o paciente quando todas as requisições já passaram pelo filtro e esperam a trava.</summary>
    private async Task<HttpResponseMessage[]> HoldLockAsync(
        Guid patientId, Func<ZelarDbContext, Task> meanwhile, params Func<Task<HttpResponseMessage>>[] requests)
    {
        Task<HttpResponseMessage>[] sent = [];
        await UsingDatabaseAsync(async database =>
        {
            await using var transaction = await database.Database.BeginTransactionAsync(Cancellation);
            await PatientEndpoints.LockPatientAsync(database, patientId, Cancellation);
            sent = [.. requests.Select(request => request())];
            await WaitForBlockedAsync(sent.Length);
            await meanwhile(database);
            await transaction.CommitAsync(Cancellation);
        });
        return await Task.WhenAll(sent);
    }

    private Task WaitForBlockedAsync(int count) => UsingDatabaseAsync(async database =>
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(Cancellation);
        timeout.CancelAfter(TimeSpan.FromSeconds(10));
        while (await database.Database.SqlQuery<int>($"""
            SELECT count(*)::int AS "Value" FROM pg_stat_activity
            WHERE datname = current_database() AND wait_event_type = 'Lock' AND query LIKE '%"Patients"%'
            """).SingleAsync(timeout.Token) < count)
        {
            await Task.Delay(10, timeout.Token);
        }
    });

    private Task SendQueuedEmailsAsync() =>
        _api.Services.GetRequiredService<EmailQueue>().SendPendingAsync(Cancellation);

    private static string InviteRoute(JsonNode invitation) => $"/api/v1/invitations/{invitation["code"]}";

    private static JsonObject NewInvitation(string contact = "(11) 97777-8899") => new()
    {
        ["name"] = "Joana Silva",
        ["relation"] = "Cuidadora",
        ["contact"] = contact,
        ["roles"] = new JsonArray("caregiver"),
    };

    private static async Task<JsonNode> InviteAsync(
        HttpClient client, Guid patientId, string contact = "(11) 97777-8899") =>
        await ReadAsync(await client.PostAsJsonAsync(
            Route(patientId, "invitations"), NewInvitation(contact), Cancellation));

    private static async Task<JsonNode> InviteResponsibleAsync(HttpClient client, Guid patientId)
    {
        var body = NewInvitation("joana@exemplo.com");
        body["roles"] = new JsonArray("responsible");
        return await ReadAsync(
            await client.PostAsJsonAsync(Route(patientId, "invitations"), body, Cancellation));
    }

    private static Task<HttpResponseMessage> AcceptAsync(HttpClient client, JsonNode invitation) =>
        client.PostAsync($"{InviteRoute(invitation)}/accept", null, Cancellation);

    private static Task<HttpResponseMessage> ResendAsync(HttpClient client, Guid patientId, JsonNode invitation) =>
        client.PostAsync(Route(patientId, $"invitations/{invitation["id"]}/resend"), null, Cancellation);

    private static Task<HttpResponseMessage> ChangeRolesAsync(
        HttpClient client, Guid patientId, Guid userId, params string[] roles) =>
        client.PutAsJsonAsync(Route(patientId, $"members/{userId}/roles"), new { roles }, Cancellation);

    private static async Task SignInAsync(HttpClient client, string email)
    {
        var response = await client.PostAsJsonAsync(
            "/api/v1/auth/sign-in", new { email, password = "senha-boa-1" }, Cancellation);
        Authorize(client, await response.Content.ReadFromJsonAsync<Session>(Cancellation));
    }
}
