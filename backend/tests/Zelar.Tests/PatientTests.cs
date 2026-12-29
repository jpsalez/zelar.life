using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Zelar.Api.Common;
using Zelar.Api.Data;
using Zelar.Api.Modules.Assistant;
using Zelar.Api.Modules.Auth;
using Zelar.Api.Modules.Team;

namespace Zelar.Tests;

public sealed partial class PatientTests : IDisposable
{
    private readonly ScriptedTranscriber _transcriber = new();
    private readonly ScriptedEmbedder _embedder = new();
    private readonly CapturedLogs _logs = new();
    private readonly FakeClock _clock = new(new DateTimeOffset(2030, 1, 2, 2, 0, 0, TimeSpan.Zero));
    private readonly WebApplicationFactory<Program> _api;
    private readonly string _filesPath;
    private readonly List<(HttpClient Client, string Email)> _accounts = [];

    public PatientTests(ApiFactory factory)
    {
        _filesPath = factory.FilesPath;
        _api = factory.CreateIsolated(builder => builder
            .UseSetting("Ai:DailyLimit", "5")
            .ConfigureTestServices(services => services
                .AddSingleton<TimeProvider>(_clock)
                .AddSingleton<IAssistantModel>(_model)
                .AddSingleton<IEmailSender>(_emails)
                .AddSingleton<ITranscriber>(_transcriber)
                .AddSingleton<IEmbedder>(_embedder)
                .AddSingleton<IAssistantTool>(_tool))
            // Todos os níveis: um vazamento sairia mais provavelmente num LogInformation.
            .ConfigureLogging(logging => logging.AddProvider(_logs)
                .AddFilter<CapturedLogs>(null, LogLevel.Trace)));
    }

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    public void Dispose() => _api.Dispose();

    [Fact]
    public async Task New_patient_is_listed_with_its_creator_as_responsible()
    {
        var (client, _) = await SignUpAsync();

        var response = await client.PostAsJsonAsync("/api/v1/patients", NewPatient(), Cancellation);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var item = Assert.Single((await GetAsync(client, "/api/v1/patients")).AsArray())!;
        Assert.Equal("Dona Maria", item["name"]!.GetValue<string>());
        Assert.Equal("1942-05-03", item["birthDate"]!.GetValue<string>());
        Assert.Equal("""["responsible","caregiver","family"]""", item["roles"]!.ToJsonString());
        Assert.False(item["assistantOff"]!.GetValue<bool>());
        Assert.False(item["consentRevoked"]!.GetValue<bool>());
        var consent = await GetAsync(client, Route(item["id"]!.GetValue<Guid>(), "consent"));
        Assert.Equal("family", consent["givenAs"]!.GetValue<string>());
        Assert.Equal("Dona Maria", consent["onBehalfOf"]!.GetValue<string>());
        Assert.Equal("1.0", consent["version"]!.GetValue<string>());
        Assert.Equal(_clock.Now, consent["givenAt"]!.GetValue<DateTimeOffset>());
    }

    [Theory]
    [InlineData("consent.healthData", "false")]
    [InlineData("consent.declaredLegitimacy", "false")]
    [InlineData("consent", "null")]
    [InlineData("nickname", "\"  \"")]
    [InlineData("birthDate", "\"2030-01-02\"")] // ainda é dia 1º em São Paulo
    [InlineData("address.street", "\"\"")]
    public async Task C1_5_Sem_consentimento_ou_dado_obrigatorio_nao_cria(string field, string value)
    {
        var (client, userId) = await SignUpAsync();
        var body = NewPatient();
        var path = field.Split('.');
        (path.Length == 1 ? body : body[path[0]]!.AsObject())[path[^1]] = JsonNode.Parse(value);

        var response = await client.PostAsJsonAsync("/api/v1/patients", body, Cancellation);

        await AssertErrorAsync(response, HttpStatusCode.BadRequest, "validation");
        await UsingDatabaseAsync(async database => Assert.False(
            await database.Patients.AnyAsync(patient => patient.CreatedByUserId == userId, Cancellation)));
    }

    [Theory]
    [InlineData("""{"mobility": "segredo\u0000"}""")]
    [InlineData("""{"allergies": ["segredo\u0000"]}""")]
    [InlineData("""{"coverage": [null]}""")]
    [InlineData("""{"conditions": [null]}""")]
    public async Task Null_character_or_null_item_is_refused_and_nothing_changes(string changes)
    {
        var (client, _) = await SignUpAsync();
        var patientId = await CreatePatientAsync(client);
        var version = (await GetAsync(client, Route(patientId, "profile")))["version"]!;
        var before = await ReadAsync(await PatchProfileAsync(client, patientId, version, """
            {"conditions": ["Diabetes"], "coverage": [{"days": [1], "from": "08:00", "to": "12:00"}]}
            """));

        var response = await PatchProfileAsync(client, patientId, before["version"]!, changes);

        await AssertErrorAsync(response, HttpStatusCode.BadRequest, "validation");
        Assert.Equal(before.ToJsonString(), (await GetAsync(client, Route(patientId, "profile"))).ToJsonString());
    }

    [Theory]
    [InlineData("conditions")]
    [InlineData("allergies")]
    public async Task List_items_have_a_size_limit(string field)
    {
        var (client, _) = await SignUpAsync();
        var patientId = await CreatePatientAsync(client);
        var version = (await GetAsync(client, Route(patientId, "profile")))["version"]!;

        var response = await PatchProfileAsync(
            client, patientId, version, $$"""{"{{field}}": ["{{new string('a', 101)}}"]}""");

        var problem = await AssertErrorAsync(response, HttpStatusCode.BadRequest, "validation");
        Assert.True(problem.GetProperty("errors").TryGetProperty(field, out _));
    }

    [Fact]
    public async Task Nested_validation_errors_are_keyed_in_camel_case()
    {
        var (client, _) = await SignUpAsync();
        var body = NewPatient();
        body["consent"]!["declaredLegitimacy"] = false;

        var response = await client.PostAsJsonAsync("/api/v1/patients", body, Cancellation);

        var problem = await AssertErrorAsync(response, HttpStatusCode.BadRequest, "validation");
        Assert.True(problem.GetProperty("errors").TryGetProperty("consent.declaredLegitimacy", out _));
    }

    [Theory]
    [InlineData("""{"mobility": ""}""", HttpStatusCode.OK, false)]
    [InlineData("""{"mobility": "Usa andador"}""", HttpStatusCode.Conflict, true)]
    public async Task R13_Profile_returned_without_an_edit_is_audited_as_a_view(
        string changes, HttpStatusCode expected, bool stale)
    {
        var (client, _) = await SignUpAsync();
        var patientId = await CreatePatientAsync(client);
        var version = (await GetAsync(client, Route(patientId, "profile")))["version"]!.GetValue<uint>();

        var response = await PatchProfileAsync(client, patientId, JsonValue.Create(stale ? version - 1 : version), changes);

        Assert.Equal(expected, response.StatusCode);
        await UsingDatabaseAsync(async database => Assert.Equal(
            2, await database.AuditEntries.CountAsync(
                entry => entry.PatientId == patientId && entry.Action == "view", Cancellation)));
    }

    [Fact]
    public async Task R7_Patient_consenting_for_themselves_needs_no_legitimacy()
    {
        var (client, _) = await SignUpAsync();
        var body = NewPatient();
        body["consent"]!["givenAs"] = "patient";
        body["consent"]!["declaredLegitimacy"] = false;

        var response = await client.PostAsJsonAsync("/api/v1/patients", body, Cancellation);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
    }

    [Fact]
    public async Task C1_6_Sem_IA_assistantOff()
    {
        var (client, _) = await SignUpAsync();
        var body = NewPatient();
        body["consent"]!["aiProcessing"] = false;

        var response = await client.PostAsJsonAsync("/api/v1/patients", body, Cancellation);

        Assert.True((await ReadAsync(response))["assistantOff"]!.GetValue<bool>());
    }

    [Theory]
    [InlineData(Role.Caregiver, HttpStatusCode.Forbidden)]
    [InlineData(Role.Family, HttpStatusCode.Forbidden)]
    [InlineData(Role.Responsible, HttpStatusCode.Created)]
    public async Task R9_Only_who_has_no_patient_or_is_responsible_creates(Role role, HttpStatusCode expected)
    {
        var (owner, _) = await SignUpAsync();
        var patientId = await CreatePatientAsync(owner);
        var (client, userId) = await SignUpAsync();
        await AddMemberAsync(userId, patientId, role);

        var response = await client.PostAsJsonAsync("/api/v1/patients", NewPatient(), Cancellation);

        Assert.Equal(expected, response.StatusCode);
    }

    [Fact]
    public async Task Profile_edit_keeps_absent_fields_and_is_audited()
    {
        var (client, userId) = await SignUpAsync();
        var patientId = await CreatePatientAsync(client);
        var created = await GetAsync(client, Route(patientId, "profile"));

        var edited = await ReadAsync(await PatchProfileAsync(client, patientId, created["version"]!, """
            {
              "healthPlan": {"name": "Unimed", "number": "0012345"},
              "allergies": ["Penicilina", " "],
              "coverage": [{"days": [1, 0, 1], "from": "22:00", "to": "06:00"}],
              "routine": {"wakeUp": "07:00", "meals": "12:00"}
            }
            """));
        var removed = await ReadAsync(await PatchProfileAsync(
            client, patientId, edited["version"]!, """{"healthPlan": null, "routine": {"wakeUp": ""}}"""));

        Assert.Equal("Unimed", edited["healthPlan"]!["name"]!.GetValue<string>());
        Assert.Equal("""["Penicilina"]""", edited["allergies"]!.ToJsonString());
        Assert.Equal("""[{"days":[0,1],"from":"22:00","to":"06:00"}]""", edited["coverage"]!.ToJsonString());
        Assert.Equal("""{"wakeUp":"07:00","meals":"","bedtime":""}""", edited["routine"]!.ToJsonString());
        Assert.Null(removed["healthPlan"]);
        Assert.Equal("", removed["routine"]!["wakeUp"]!.GetValue<string>());
        Assert.Equal("""["Penicilina"]""", removed["allergies"]!.ToJsonString());
        var reread = await GetAsync(client, Route(patientId, "profile"));
        Assert.Equal(removed.ToJsonString(), reread.ToJsonString());
        var item = Assert.Single((await GetAsync(client, "/api/v1/patients")).AsArray())!;
        Assert.True(item["hasAllergy"]!.GetValue<bool>());

        var audit = (await GetAsync(client, Route(patientId, "audit")))["items"]!.AsArray();
        // Duas leituras e duas edições, além do cadastro do paciente e do consentimento.
        Assert.Equal(
            ["create", "create", "update", "update", "view", "view"],
            audit.Select(entry => entry!["action"]!.GetValue<string>()).Order());
        var update = audit.Last(entry => entry!["action"]!.GetValue<string>() == "update")!;
        Assert.Equal("form", update["via"]!.GetValue<string>());
        Assert.Equal(userId, update["actorUserId"]!.GetValue<Guid>());
        Assert.Equal("Carla", update["actorName"]!.GetValue<string>());
    }

    [Fact]
    public async Task Stale_version_responds_conflict_with_the_current_profile()
    {
        var (client, _) = await SignUpAsync();
        var patientId = await CreatePatientAsync(client);
        var version = (await GetAsync(client, Route(patientId, "profile")))["version"]!;
        // Só a cobertura, que fica em outra tabela, também muda a versão.
        await ReadAsync(await PatchProfileAsync(
            client, patientId, version, """{"coverage": [{"days": [1], "from": "00:00", "to": "00:00"}]}"""));

        var response = await PatchProfileAsync(client, patientId, version, """{"mobility": "Usa andador"}""");

        var problem = await AssertErrorAsync(response, HttpStatusCode.Conflict, "conflict");
        var current = problem.GetProperty("current");
        Assert.Equal(1, current.GetProperty("coverage").GetArrayLength());
        Assert.Equal("", current.GetProperty("mobility").GetString());
        Assert.NotEqual(version.GetValue<uint>(), current.GetProperty("version").GetUInt32());
    }

    [Fact]
    public async Task Two_edits_of_the_same_version_at_once_save_only_one()
    {
        var (client, _) = await SignUpAsync();
        var patientId = await CreatePatientAsync(client);
        var version = (await GetAsync(client, Route(patientId, "profile")))["version"]!;

        var responses = await Task.WhenAll(
            PatchProfileAsync(client, patientId, version, """{"mobility": "Usa andador"}"""),
            PatchProfileAsync(client, patientId, version, """{"mobility": "Usa bengala"}"""));

        Assert.Equal(
            [HttpStatusCode.OK, HttpStatusCode.Conflict], responses.Select(response => response.StatusCode).Order());
    }

    [Theory]
    [InlineData("""{"fullName": " "}""")]
    [InlineData("""{"birthDate": "2031-01-01"}""")]
    [InlineData("""{"address": {"street": "Rua A", "complement": "", "city": ""}}""")]
    [InlineData("""{"routine": {"bedtime": "25:00"}}""")]
    [InlineData("""{"coverage": [{"days": [7], "from": "08:00", "to": "12:00"}]}""")]
    public async Task R8_Invalid_profile_change_is_refused(string changes)
    {
        var (client, _) = await SignUpAsync();
        var patientId = await CreatePatientAsync(client);
        var before = await GetAsync(client, Route(patientId, "profile"));

        var response = await PatchProfileAsync(client, patientId, before["version"]!, changes);

        await AssertErrorAsync(response, HttpStatusCode.BadRequest, "validation");
        Assert.Equal(before.ToJsonString(), (await GetAsync(client, Route(patientId, "profile"))).ToJsonString());
    }

    [Fact]
    public async Task R11_R12_Consent_history_is_kept_and_revocation_blocks_health_changes()
    {
        var (client, userId) = await SignUpAsync();
        var patientId = await CreatePatientAsync(client);
        var consentRoute = Route(patientId, "consent");
        var choices = new { aiProcessing = false, photos = true };
        await ReadAsync(await client.PatchAsJsonAsync(consentRoute, choices, Cancellation));
        await ReadAsync(await client.PatchAsJsonAsync(consentRoute, choices, Cancellation));

        for (var attempt = 0; attempt < 2; attempt++)
        {
            var revoked = await client.PostAsync($"{consentRoute}/revoke", null, Cancellation);
            Assert.Equal(HttpStatusCode.NoContent, revoked.StatusCode);
        }

        var item = Assert.Single((await GetAsync(client, "/api/v1/patients")).AsArray())!;
        Assert.True(item["consentRevoked"]!.GetValue<bool>());
        Assert.True(item["assistantOff"]!.GetValue<bool>());
        Assert.Equal(HttpStatusCode.NoContent, (await client.GetAsync(consentRoute, Cancellation)).StatusCode);
        await AssertErrorAsync(
            await client.PatchAsJsonAsync(consentRoute, choices, Cancellation),
            HttpStatusCode.Conflict, "consent_required");
        var version = (await GetAsync(client, Route(patientId, "profile")))["version"]!;
        await AssertErrorAsync(
            await PatchProfileAsync(client, patientId, version, """{"mobility": "Usa andador"}"""),
            HttpStatusCode.Conflict, "consent_required");
        var address = await PatchProfileAsync(
            client, patientId, version, """{"address": {"street": "Rua B", "complement": "", "city": "Santos"}}""");
        Assert.Equal(HttpStatusCode.OK, address.StatusCode);

        var given = await client.PostAsJsonAsync(consentRoute, NewPatient()["consent"], Cancellation);

        Assert.Equal(HttpStatusCode.Created, given.StatusCode);
        await UsingDatabaseAsync(async database =>
        {
            var history = await database.Consents
                .Where(consent => consent.PatientId == patientId)
                .OrderBy(consent => consent.Id)
                .ToListAsync(Cancellation);
            Assert.Equal(3, history.Count);
            Assert.Single(history, consent => consent.SupersededAt != null && consent.AiProcessing);
            Assert.Single(history, consent => consent.RevokedByUserId == userId && consent.Photos);
            Assert.Single(history, consent => consent.RevokedAt == null && consent.SupersededAt == null);
        });
    }

    [Fact]
    public async Task Non_members_and_removed_members_get_not_found()
    {
        var (owner, _) = await SignUpAsync();
        var patientId = await CreatePatientAsync(owner);
        var (stranger, _) = await SignUpAsync();
        var (removed, removedId) = await SignUpAsync();
        await AddMemberAsync(removedId, patientId, Role.Responsible, removedAt: _clock.Now);

        foreach (var client in new[] { stranger, removed })
        {
            foreach (var request in PatientRequests(patientId)
                .Append(new(HttpMethod.Get, Route(patientId, "profile")))
                .Append(new(HttpMethod.Get, Route(patientId, "members")))
                .Append(new(HttpMethod.Post, Route(patientId, "leave"))))
            {
                await AssertErrorAsync(
                    await client.SendAsync(request, Cancellation), HttpStatusCode.NotFound, "not_found");
            }

            Assert.Empty((await GetAsync(client, "/api/v1/patients")).AsArray());
        }
    }

    [Theory]
    [InlineData(Role.Caregiver)]
    [InlineData(Role.Family)]
    public async Task Member_who_is_not_responsible_only_reads_the_profile(Role role)
    {
        var (owner, _) = await SignUpAsync();
        var patientId = await CreatePatientAsync(owner);
        var (client, userId) = await SignUpAsync();
        await AddMemberAsync(userId, patientId, role);

        await GetAsync(client, Route(patientId, "profile"));
        foreach (var request in PatientRequests(patientId))
        {
            await AssertErrorAsync(
                await client.SendAsync(request, Cancellation), HttpStatusCode.Forbidden, "forbidden");
        }
    }

    [Fact]
    public async Task Audit_is_paged_from_newest_to_oldest()
    {
        var (client, _) = await SignUpAsync();
        var patientId = await CreatePatientAsync(client);
        for (var view = 0; view < 50; view++)
        {
            _clock.Now = _clock.Now.AddSeconds(1);
            await GetAsync(client, Route(patientId, "profile"));
        }

        var first = await GetAsync(client, Route(patientId, "audit"));
        var second = await GetAsync(client, $"{Route(patientId, "audit")}?cursor={first["nextCursor"]}");

        Assert.Equal(50, first["items"]!.AsArray().Count);
        Assert.Equal(["create", "create"], second["items"]!.AsArray().Select(e => e!["action"]!.GetValue<string>()));
        Assert.Null(second["nextCursor"]);
    }

    private static string Route(Guid patientId, string resource) => $"/api/v1/patients/{patientId}/{resource}";

    /// <summary>Tudo o que só o responsável pode fazer.</summary>
    private static HttpRequestMessage[] PatientRequests(Guid patientId) =>
    [
        new(HttpMethod.Patch, Route(patientId, "profile")) { Content = JsonContent.Create(new { version = 1 }) },
        new(HttpMethod.Get, Route(patientId, "consent")),
        new(HttpMethod.Post, Route(patientId, "consent")) { Content = JsonContent.Create(NewPatient()["consent"]) },
        new(HttpMethod.Patch, Route(patientId, "consent"))
        {
            Content = JsonContent.Create(new { aiProcessing = true, photos = true }),
        },
        new(HttpMethod.Post, Route(patientId, "consent/revoke")),
        new(HttpMethod.Get, Route(patientId, "audit")),
        new(HttpMethod.Get, Route(patientId, "export")),
        new(HttpMethod.Post, Route(patientId, "deletion"))
        {
            Content = JsonContent.Create(new { confirmation = "Dona Maria" }),
        },
        new(HttpMethod.Delete, Route(patientId, "deletion")),
        new(HttpMethod.Get, Route(patientId, "invitations")),
        new(HttpMethod.Post, Route(patientId, "invitations")) { Content = JsonContent.Create(NewInvitation()) },
        new(HttpMethod.Post, Route(patientId, $"invitations/{Guid.NewGuid()}/resend")),
        new(HttpMethod.Delete, Route(patientId, $"invitations/{Guid.NewGuid()}")),
        new(HttpMethod.Put, Route(patientId, $"members/{Guid.NewGuid()}/roles"))
        {
            Content = JsonContent.Create(new { roles = new[] { "family" } }),
        },
        new(HttpMethod.Delete, Route(patientId, $"members/{Guid.NewGuid()}")),
        new(HttpMethod.Get, Route(patientId, "caregivers")),
        new(HttpMethod.Post, Route(patientId, "shifts")) { Content = JsonContent.Create(AnyShift()) },
        new(HttpMethod.Put, Route(patientId, $"shifts/{Guid.NewGuid()}")) { Content = JsonContent.Create(AnyShift()) },
        new(HttpMethod.Delete, Route(patientId, $"shifts/{Guid.NewGuid()}")),
        new(HttpMethod.Post, Route(patientId, $"shift-requests/{Guid.NewGuid()}/answer"))
        {
            Content = JsonContent.Create(new { accept = true }),
        },
    ];

    private static JsonObject NewPatient() => JsonNode.Parse("""
        {
          "fullName": "Maria Aparecida da Silva",
          "nickname": "Dona Maria",
          "birthDate": "1942-05-03",
          "address": {"street": "R. das Flores, 120", "complement": "Ap 32", "city": "São Paulo"},
          "consent": {
            "givenAs": "family",
            "givenByName": "Carla Souza",
            "healthData": true,
            "aiProcessing": true,
            "photos": false,
            "declaredLegitimacy": true
          }
        }
        """)!.AsObject();

    private async Task<(HttpClient Client, Guid UserId)> SignUpAsync(string? email = null)
    {
        var client = _api.CreateClient();
        email ??= $"{Guid.NewGuid():N}@exemplo.com";
        var response = await client.PostAsJsonAsync("/api/v1/auth/sign-up", NewAccount(email), Cancellation);
        _accounts.Add((client, email));
        return (client, Authorize(client, await response.Content.ReadFromJsonAsync<Session>(Cancellation)));
    }

    private static object NewAccount(string? email = null, string? inviteCode = null) => new
    {
        name = "Carla",
        email = email ?? $"{Guid.NewGuid():N}@exemplo.com",
        phone = "11912345678",
        password = "senha-boa-1",
        acceptedTerms = true,
        inviteCode,
    };

    private static Guid Authorize(HttpClient client, Session? session)
    {
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", session!.AccessToken);
        return session.User.Id;
    }

    private static async Task<Guid> CreatePatientAsync(HttpClient client) =>
        (await ReadAsync(await client.PostAsJsonAsync("/api/v1/patients", NewPatient(), Cancellation)))["id"]!
            .GetValue<Guid>();

    private Task AddMemberAsync(Guid userId, Guid patientId, Role role, DateTimeOffset? removedAt = null) =>
        UsingDatabaseAsync(async database =>
        {
            database.Add(new Membership
            {
                UserId = userId,
                PatientId = patientId,
                // O responsável da família, como a migração deixa quem só tinha esse papel.
                Roles = Membership.Complete(role == Role.Responsible ? [role, Role.Family] : [role]),
                Relation = "Outro",
                JoinedAt = _clock.Now,
                RemovedAt = removedAt,
            });
            await database.SaveChangesAsync(Cancellation);
        });

    private async Task UsingDatabaseAsync(Func<ZelarDbContext, Task> action)
    {
        await using var scope = _api.Services.CreateAsyncScope();
        await action(scope.ServiceProvider.GetRequiredService<ZelarDbContext>());
    }

    private static Task<HttpResponseMessage> PatchProfileAsync(
        HttpClient client, Guid patientId, JsonNode version, string changes)
    {
        var body = JsonNode.Parse(changes)!.AsObject();
        body["version"] = version.GetValue<uint>();
        return client.PatchAsJsonAsync(Route(patientId, "profile"), body, Cancellation);
    }

    private static async Task<JsonNode> GetAsync(HttpClient client, string route) =>
        await ReadAsync(await client.GetAsync(route, Cancellation));

    private static async Task<JsonNode> ReadAsync(HttpResponseMessage response)
    {
        var body = await response.Content.ReadAsStringAsync(Cancellation);
        Assert.True(response.IsSuccessStatusCode, $"{(int)response.StatusCode} {body}");
        return JsonNode.Parse(body)!;
    }

    private static async Task<JsonElement> AssertErrorAsync(
        HttpResponseMessage response, HttpStatusCode status, string code)
    {
        Assert.Equal(status, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>(Cancellation);
        Assert.Equal(code, problem.GetProperty("code").GetString());
        return problem;
    }
}
