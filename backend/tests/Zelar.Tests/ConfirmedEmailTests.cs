using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Zelar.Api.Common;
using Zelar.Api.Data;
using Zelar.Api.Modules.Auth;

namespace Zelar.Tests;

/// <summary>Com <c>Auth:RequireConfirmedEmail</c>, a conta sem e-mail confirmado entra e não passa da própria conta.</summary>
public sealed class ConfirmedEmailTests : IDisposable
{
    private readonly FakeClock _clock = new(new DateTimeOffset(2030, 1, 2, 3, 0, 0, TimeSpan.Zero));
    private readonly Outbox _outbox = new();
    private readonly ApiFactory _factory;
    private readonly WebApplicationFactory<Program> _api;

    public ConfirmedEmailTests(ApiFactory factory)
    {
        _factory = factory;
        _api = CreateApi(required: true);
    }

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    public void Dispose() => _api.Dispose();

    [Fact]
    public async Task Unconfirmed_account_signs_in_but_is_kept_out_of_the_care_until_it_confirms()
    {
        var (client, _) = await SignUpAsync(_api, "nova@exemplo.com");

        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/v1/auth/me", Cancellation)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/v1/auth/two-factor", Cancellation)).StatusCode);
        // A lista, vazia para a conta nova, é o que a tela de emergência consulta.
        Assert.Equal(0, (await ReadAsync(await client.GetAsync("/api/v1/patients", Cancellation))).GetArrayLength());
        await AssertUnconfirmedAsync(await client.PostAsJsonAsync("/api/v1/patients", NewPatient(), Cancellation));
        await AssertUnconfirmedAsync(await client.GetAsync("/api/v1/inbox", Cancellation));

        await ConfirmAsync(client, "nova@exemplo.com");

        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/v1/inbox", Cancellation)).StatusCode);
        Assert.Equal(
            HttpStatusCode.Created,
            (await client.PostAsJsonAsync("/api/v1/patients", NewPatient(), Cancellation)).StatusCode);
    }

    [Fact]
    public async Task Unconfirmed_account_sees_the_invitation_and_cannot_accept_it_not_even_when_signing_up()
    {
        var (owner, _) = await SignUpAsync(_api, "dona@exemplo.com");
        await ConfirmAsync(owner, "dona@exemplo.com");
        var patient = await ReadAsync(await owner.PostAsJsonAsync("/api/v1/patients", NewPatient(), Cancellation));
        var invitation = await ReadAsync(await owner.PostAsJsonAsync(
            $"/api/v1/patients/{patient.GetProperty("id").GetString()}/invitations",
            new { name = "Joana", relation = "Cuidadora", contact = "joana@exemplo.com", roles = new[] { "caregiver" } },
            Cancellation));
        var code = invitation.GetProperty("code").GetString();

        var (guest, _) = await SignUpAsync(_api, "joana@exemplo.com", code);

        var preview = await ReadAsync(await guest.GetAsync($"/api/v1/invitations/{code}", Cancellation));
        Assert.Equal("pending", preview.GetProperty("status").GetString());
        await AssertUnconfirmedAsync(await guest.PostAsync($"/api/v1/invitations/{code}/accept", null, Cancellation));
        await AssertUnconfirmedAsync(await guest.PostAsync($"/api/v1/invitations/{code}/decline", null, Cancellation));
        await ConfirmAsync(guest, "joana@exemplo.com");
        Assert.Equal(
            HttpStatusCode.OK,
            (await guest.PostAsync($"/api/v1/invitations/{code}/accept", null, Cancellation)).StatusCode);
    }

    [Fact]
    public async Task Account_from_before_the_rule_loses_access_to_its_patient_until_it_confirms()
    {
        var (client, userId) = await SignUpAsync(_api, "antiga@exemplo.com");
        await ConfirmAsync(client, "antiga@exemplo.com");
        var patient = await ReadAsync(await client.PostAsJsonAsync("/api/v1/patients", NewPatient(), Cancellation));
        var profile = $"/api/v1/patients/{patient.GetProperty("id").GetString()}/profile";
        await UnconfirmAsync(userId);

        await AssertUnconfirmedAsync(await client.GetAsync(profile, Cancellation));
        Assert.Equal(HttpStatusCode.NoContent, (await ResendAsync(client)).StatusCode);
        await ConfirmAsync(client, "antiga@exemplo.com");

        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync(profile, Cancellation)).StatusCode);
    }

    [Fact]
    public async Task Member_from_before_the_rule_still_raises_and_ends_an_emergency()
    {
        var (client, userId) = await SignUpAsync(_api, "antiga@exemplo.com");
        await ConfirmAsync(client, "antiga@exemplo.com");
        var patient = await ReadAsync(await client.PostAsJsonAsync("/api/v1/patients", NewPatient(), Cancellation));
        var route = $"/api/v1/patients/{patient.GetProperty("id").GetString()}";
        await UnconfirmAsync(userId);

        var raised = await client.PostAsJsonAsync(
            $"{route}/emergencies", new { id = Guid.CreateVersion7(), source = "button", startedAt = _clock.Now },
            Cancellation);

        Assert.Equal(HttpStatusCode.Created, raised.StatusCode);
        var emergencyId = (await ReadAsync(raised)).GetProperty("id").GetString();
        // O que a tela de emergência lê: por quem chamar, a emergência aberta e a ficha.
        Assert.Equal(1, (await ReadAsync(await client.GetAsync("/api/v1/patients", Cancellation))).GetArrayLength());
        await ReadAsync(await client.GetAsync($"{route}/emergencies/active", Cancellation));
        await ReadAsync(await client.GetAsync($"{route}/emergency-sheet", Cancellation));
        await ReadAsync(await client.PostAsJsonAsync(
            $"{route}/emergencies/{emergencyId}/close", new { outcome = "mistake" }, Cancellation));
        // O resto do cuidado segue fechado.
        await AssertUnconfirmedAsync(await client.GetAsync($"{route}/profile", Cancellation));
        await AssertUnconfirmedAsync(await client.GetAsync($"{route}/plan", Cancellation));
        await AssertUnconfirmedAsync(await client.GetAsync("/api/v1/inbox", Cancellation));
    }

    [Theory]
    [InlineData("{")]
    [InlineData("{}")]
    public async Task Refusal_does_not_depend_on_the_request_being_well_formed(string body)
    {
        var (client, _) = await SignUpAsync(_api, "nova@exemplo.com");
        using var content = new StringContent(body, System.Text.Encoding.UTF8, "application/json");

        await AssertUnconfirmedAsync(await client.PostAsync("/api/v1/patients", content, Cancellation));
    }

    [Fact]
    public async Task Resending_stops_at_five_links_a_day_for_the_account()
    {
        var (client, _) = await SignUpAsync(_api, "nova@exemplo.com");
        // O do cadastro é o primeiro dos cinco.
        for (var attempt = 0; attempt < 6; attempt++)
        {
            _clock.Now += TimeSpan.FromMinutes(1);
            Assert.Equal(HttpStatusCode.NoContent, (await ResendAsync(client)).StatusCode);
        }

        await SendEmailsAsync();
        Assert.Equal(5, _outbox.Messages.Count);
        _clock.Now += TimeSpan.FromHours(24) - TimeSpan.FromMinutes(6);
        // O token de acesso venceu no caminho.
        var later = await client.PostAsJsonAsync(
            "/api/v1/auth/sign-in", new { email = "nova@exemplo.com", password = "senha-boa-1" }, Cancellation);
        client.DefaultRequestHeaders.Authorization =
            new("Bearer", (await later.Content.ReadFromJsonAsync<Session>(Cancellation))!.AccessToken);
        Assert.Equal(HttpStatusCode.NoContent, (await ResendAsync(client)).StatusCode);
        await SendEmailsAsync();

        Assert.Equal(6, _outbox.Messages.Count);
    }

    [Fact]
    public async Task Resending_sends_one_link_a_minute_to_the_account_and_answers_the_same_every_time()
    {
        var (client, _) = await SignUpAsync(_api, "nova@exemplo.com");
        var (other, _) = await SignUpAsync(_api, "outra@exemplo.com");
        await SendEmailsAsync();
        Assert.Equal(2, _outbox.Messages.Count);

        // O do cadastro saiu agora: o primeiro reenvio já espera.
        var early = await ResendAsync(client);
        _clock.Now += TimeSpan.FromMinutes(1);
        var responses = await Task.WhenAll(Enumerable.Range(0, 4).Select(_ => ResendAsync(client)));
        await SendEmailsAsync();

        Assert.All(responses.Append(early), response => Assert.Equal(HttpStatusCode.NoContent, response.StatusCode));
        Assert.Equal(3, _outbox.Messages.Count);
        Assert.Equal("nova@exemplo.com", _outbox.Messages[^1].To);
        // O limite é por conta.
        await ResendAsync(other);
        await SendEmailsAsync();
        Assert.Equal(4, _outbox.Messages.Count);

        await ConfirmAsync(client, "nova@exemplo.com");
        _clock.Now += TimeSpan.FromMinutes(1);
        Assert.Equal(HttpStatusCode.NoContent, (await ResendAsync(client)).StatusCode);
        await SendEmailsAsync();
        Assert.Equal(4, _outbox.Messages.Count);
    }

    [Fact]
    public async Task Resending_needs_an_account()
    {
        using var anonymous = _api.CreateClient();

        Assert.Equal(HttpStatusCode.Unauthorized, (await ResendAsync(anonymous)).StatusCode);
    }

    [Fact]
    public async Task Without_the_setting_the_unconfirmed_account_is_not_held_back_and_the_invitation_joins_at_sign_up()
    {
        using var api = CreateApi(required: false);
        var (owner, _) = await SignUpAsync(api, "dona@exemplo.com");
        var patient = await ReadAsync(await owner.PostAsJsonAsync("/api/v1/patients", NewPatient(), Cancellation));
        var invitation = await ReadAsync(await owner.PostAsJsonAsync(
            $"/api/v1/patients/{patient.GetProperty("id").GetString()}/invitations",
            new { name = "Joana", relation = "Cuidadora", contact = "joana@exemplo.com", roles = new[] { "caregiver" } },
            Cancellation));

        var (guest, _) = await SignUpAsync(api, "joana@exemplo.com", invitation.GetProperty("code").GetString());

        var patients = await ReadAsync(await guest.GetAsync("/api/v1/patients", Cancellation));
        Assert.Equal(1, patients.GetArrayLength());
    }

    [Fact]
    public async Task Without_an_email_provider_the_invitation_is_not_said_to_be_emailed()
    {
        using var api = _factory.CreateIsolated(_ => { });
        var (owner, _) = await SignUpAsync(api, "dona@exemplo.com");
        var patient = await ReadAsync(await owner.PostAsJsonAsync("/api/v1/patients", NewPatient(), Cancellation));

        var invitation = await ReadAsync(await owner.PostAsJsonAsync(
            $"/api/v1/patients/{patient.GetProperty("id").GetString()}/invitations",
            new { name = "Joana", relation = "Cuidadora", contact = "joana@exemplo.com", roles = new[] { "caregiver" } },
            Cancellation));

        Assert.False(invitation.GetProperty("emailed").GetBoolean());
        Assert.NotEmpty(invitation.GetProperty("code").GetString()!);
    }

    private WebApplicationFactory<Program> CreateApi(bool required) =>
        _factory.CreateIsolated(builder => builder
            .UseSetting(EmailConfirmation.Required, required.ToString())
            .ConfigureTestServices(services =>
            {
                services.AddSingleton<TimeProvider>(_clock);
                services.AddSingleton<IEmailSender>(_outbox);
            }));

    private static async Task<(HttpClient Client, Guid UserId)> SignUpAsync(
        WebApplicationFactory<Program> api, string email, string? inviteCode = null)
    {
        var client = api.CreateClient();
        var response = await client.PostAsJsonAsync(
            "/api/v1/auth/sign-up",
            new { name = "Carla Souza", email, phone = "11912345678", password = "senha-boa-1", acceptedTerms = true, inviteCode },
            Cancellation);
        var session = (await response.Content.ReadFromJsonAsync<Session>(Cancellation))!;
        client.DefaultRequestHeaders.Authorization = new("Bearer", session.AccessToken);
        return (client, session.User.Id);
    }

    /// <summary>Abre o último link de confirmação mandado ao endereço.</summary>
    private async Task ConfirmAsync(HttpClient client, string email)
    {
        await SendEmailsAsync();
        var token = _outbox.Messages.Last(message => message.To == email).Body.Split("/confirmar-email#token=")[1];
        var response = await client.PostAsJsonAsync("/api/v1/auth/confirm-email", new { token }, Cancellation);
        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
    }

    /// <summary>Como a conta criada antes de a confirmação ser exigida.</summary>
    private async Task UnconfirmAsync(Guid userId)
    {
        await using var scope = _api.Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<ZelarDbContext>().Users.Where(user => user.Id == userId)
            .ExecuteUpdateAsync(
                set => set.SetProperty(user => user.EmailConfirmedAt, (DateTimeOffset?)null)
                    .SetProperty(user => user.ConfirmationsSentAt, Array.Empty<DateTimeOffset>()),
                Cancellation);
    }

    private static Task<HttpResponseMessage> ResendAsync(HttpClient client) =>
        client.PostAsync("/api/v1/auth/confirm-email/resend", null, Cancellation);

    private Task SendEmailsAsync() =>
        _api.Services.GetRequiredService<EmailQueue>().SendPendingAsync(Cancellation);

    private static async Task<JsonElement> ReadAsync(HttpResponseMessage response)
    {
        Assert.True(response.IsSuccessStatusCode, response.StatusCode.ToString());
        return await response.Content.ReadFromJsonAsync<JsonElement>(Cancellation);
    }

    private static async Task AssertUnconfirmedAsync(HttpResponseMessage response)
    {
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>(Cancellation);
        Assert.Equal("email_unconfirmed", problem.GetProperty("code").GetString());
    }

    private static JsonObject NewPatient() => JsonNode.Parse("""
        {
          "fullName": "Maria Aparecida da Silva",
          "nickname": "Dona Maria",
          "birthDate": "1942-05-03",
          "address": {"street": "R. das Flores, 120", "complement": "", "city": "São Paulo"},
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

    private sealed class Outbox : IEmailSender
    {
        public List<(string To, string Body)> Messages { get; } = [];

        public Task SendAsync(string to, string subject, string body, CancellationToken cancellationToken)
        {
            lock (Messages)
            {
                Messages.Add((to, body));
            }

            return Task.CompletedTask;
        }
    }
}
