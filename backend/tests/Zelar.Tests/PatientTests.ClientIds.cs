using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using Zelar.Api.Modules.Team;

namespace Zelar.Tests;

/// <summary>O id criado no aparelho em item do plano, contato, turno, série, convite e paciente.</summary>
public sealed partial class PatientTests
{
    [Theory]
    [InlineData("medication")]
    [InlineData("contact")]
    [InlineData("shift")]
    [InlineData("series")]
    [InlineData("invitation")]
    public async Task Reenvio_da_criacao_com_o_mesmo_id_devolve_o_existente_sem_repetir_efeitos(string kind)
    {
        var team = await TeamAsync();
        var id = Guid.CreateVersion7();
        var (route, body) = NewWithId(kind, team.PatientId, team.CaregiverId, id);

        var first = await team.Owner.PostAsJsonAsync(route, body, Cancellation);
        var notices = await NoticeKindsAsync(team.Caregiver);
        var again = await team.Owner.PostAsJsonAsync(route, body, Cancellation);

        Assert.Equal(HttpStatusCode.Created, first.StatusCode);
        Assert.Equal(HttpStatusCode.Created, again.StatusCode);
        var (created, resent) = (await ReadAsync(first), await ReadAsync(again));
        // O código do convite só existe na primeira resposta: o reenvio não gera outro.
        Assert.Null(resent is JsonObject ? resent["code"] : null);
        Assert.Equal(kind == "invitation", created is JsonObject && created["code"] is not null);
        (created as JsonObject)?.Remove("code");
        (resent as JsonObject)?.Remove("code");
        Assert.True(JsonNode.DeepEquals(created, resent), resent.ToJsonString());
        Assert.Equal(notices, await NoticeKindsAsync(team.Caregiver));
        await UsingDatabaseAsync(async database => Assert.Equal(
            1, await database.AuditEntries.CountAsync(entry => entry.EntityId == id, Cancellation)));
    }

    [Theory]
    [InlineData("medication")]
    [InlineData("contact")]
    [InlineData("shift")]
    [InlineData("series")]
    [InlineData("invitation")]
    public async Task Id_de_criacao_usado_por_outra_pessoa_ou_em_outro_paciente_e_recusado(string kind)
    {
        var team = await TeamAsync();
        var (other, _) = await AddNewMemberAsync(team.PatientId, Role.Responsible);
        var otherPatientId = await CreatePatientAsync(team.Owner);
        await AddMemberAsync(team.CaregiverId, otherPatientId, Role.Caregiver);
        var id = Guid.CreateVersion7();
        var (route, body) = NewWithId(kind, team.PatientId, team.CaregiverId, id);
        await ReadAsync(await team.Owner.PostAsJsonAsync(route, body, Cancellation));

        var byOther = await other.PostAsJsonAsync(route, body, Cancellation);
        var elsewhere = await team.Owner.PostAsJsonAsync(
            NewWithId(kind, otherPatientId, team.CaregiverId, id).Route, body, Cancellation);

        await AssertErrorAsync(byOther, HttpStatusCode.Conflict, "id_in_use");
        await AssertErrorAsync(elsewhere, HttpStatusCode.Conflict, "id_in_use");
    }

    [Theory]
    [InlineData("medications")]
    [InlineData("routines")]
    public async Task Reenvio_da_criacao_de_item_do_plano_ja_excluido_e_recusado_em_vez_de_devolver_o_item(
        string kind)
    {
        var team = await TeamAsync();
        var (owner, patientId) = (team.Owner, team.PatientId);
        var body = new JsonObject
        {
            ["id"] = Guid.CreateVersion7(),
            ["input"] = kind == "medications" ? NewMedication() : NewRoutine("bath"),
        };
        var route = Route(patientId, $"plan/{kind}");
        var item = await ReadAsync(await owner.PostAsJsonAsync(route, body, Cancellation));
        (await owner.DeleteAsync($"{route}/{item["id"]}?version={item["version"]}", Cancellation))
            .EnsureSuccessStatusCode();

        var again = await owner.PostAsJsonAsync(route, body.DeepClone(), Cancellation);

        await AssertErrorAsync(again, HttpStatusCode.Conflict, "id_in_use");
    }

    [Theory]
    [InlineData("medication")]
    [InlineData("contact")]
    [InlineData("shift")]
    [InlineData("invitation")]
    public async Task Id_de_criacao_vazio_e_invalido(string kind)
    {
        var team = await TeamAsync();
        var (route, body) = NewWithId(kind, team.PatientId, team.CaregiverId, Guid.Empty);

        var response = await team.Owner.PostAsJsonAsync(route, body, Cancellation);

        await AssertErrorAsync(response, HttpStatusCode.BadRequest, "validation");
    }

    [Fact]
    public async Task Reenvio_simultaneo_da_criacao_com_o_mesmo_id_cria_um_so()
    {
        var team = await TeamAsync();
        var id = Guid.CreateVersion7();
        var (route, body) = NewWithId("contact", team.PatientId, team.CaregiverId, id);

        var responses = await Task.WhenAll(
            team.Owner.PostAsJsonAsync(route, body, Cancellation),
            team.Owner.PostAsJsonAsync(route, body, Cancellation));

        Assert.All(responses, response => Assert.Equal(HttpStatusCode.Created, response.StatusCode));
        var contacts = (await GetAsync(team.Owner, Route(team.PatientId, "plan")))["contacts"]!.AsArray();
        Assert.Single(contacts);
    }

    [Fact]
    public async Task Paciente_reenviado_com_o_mesmo_id_nao_e_criado_de_novo_e_o_id_nao_serve_a_outra_conta()
    {
        var (owner, ownerId) = await SignUpAsync();
        var (other, _) = await SignUpAsync();
        var body = NewPatient();
        body["id"] = Guid.CreateVersion7();

        var first = await ReadAsync(await owner.PostAsJsonAsync("/api/v1/patients", body, Cancellation));
        var again = await owner.PostAsJsonAsync("/api/v1/patients", body, Cancellation);
        var byOther = await other.PostAsJsonAsync("/api/v1/patients", body, Cancellation);

        Assert.Equal(HttpStatusCode.Created, again.StatusCode);
        Assert.Equal(first.ToJsonString(), (await ReadAsync(again)).ToJsonString());
        Assert.Equal(body["id"]!.GetValue<Guid>(), Id(first));
        await AssertErrorAsync(byOther, HttpStatusCode.Conflict, "id_in_use");
        Assert.Single((await GetAsync(owner, "/api/v1/patients")).AsArray());
        await UsingDatabaseAsync(async database => Assert.Equal(
            1, await database.Consents.CountAsync(consent => consent.GivenByUserId == ownerId, Cancellation)));
    }

    [Fact]
    public async Task Turno_com_o_mesmo_id_enviado_ao_mesmo_tempo_em_dois_pacientes_cria_um_e_recusa_o_outro()
    {
        var team = await TeamAsync();
        var otherPatientId = await CreatePatientAsync(team.Owner);
        await AddMemberAsync(team.CaregiverId, otherPatientId, Role.Caregiver);

        for (var day = 4; day < 9; day++)
        {
            var body = NewShift(team.CaregiverId, Local(day, 8), Local(day, 16));
            body["id"] = Guid.CreateVersion7();

            var responses = await Task.WhenAll(
                team.Owner.PostAsJsonAsync(Route(team.PatientId, "shifts"), body, Cancellation),
                team.Owner.PostAsJsonAsync(Route(otherPatientId, "shifts"), body, Cancellation));

            Assert.Single(responses, response => response.StatusCode == HttpStatusCode.Created);
            await AssertErrorAsync(
                responses.Single(response => response.StatusCode != HttpStatusCode.Created),
                HttpStatusCode.Conflict, "id_in_use");
        }
    }

    [Fact]
    public async Task Paciente_enviado_duas_vezes_ao_mesmo_tempo_com_o_mesmo_id_e_criado_uma_vez_e_os_dois_recebem()
    {
        var (owner, _) = await SignUpAsync();
        var body = NewPatient();
        body["id"] = Guid.CreateVersion7();

        var responses = await Task.WhenAll(
            owner.PostAsJsonAsync("/api/v1/patients", body, Cancellation),
            owner.PostAsJsonAsync("/api/v1/patients", body, Cancellation));

        Assert.All(responses, response => Assert.Equal(HttpStatusCode.Created, response.StatusCode));
        Assert.Equal(Id(await ReadAsync(responses[0])), Id(await ReadAsync(responses[1])));
        Assert.Single((await GetAsync(owner, "/api/v1/patients")).AsArray());
    }

    [Fact]
    public async Task Convite_cancelado_reenviado_pelo_id_volta_com_a_situacao_e_sem_codigo()
    {
        var team = await TeamAsync();
        var (route, body) = NewWithId("invitation", team.PatientId, team.CaregiverId, Guid.CreateVersion7());
        var created = await ReadAsync(await team.Owner.PostAsJsonAsync(route, body, Cancellation));
        await team.Owner.DeleteAsync($"{route}/{Id(created)}", Cancellation);

        var resent = await ReadAsync(await team.Owner.PostAsJsonAsync(route, body, Cancellation));

        Assert.Equal("pending", Text(created, "status"));
        Assert.Equal("canceled", Text(resent, "status"));
        Assert.True(resent.AsObject().ContainsKey("code"));
        Assert.Null(resent["code"]);
    }

    private static (string Route, JsonObject Body) NewWithId(string kind, Guid patientId, Guid caregiverId, Guid id)
    {
        var (resource, body) = kind switch
        {
            "medication" => ("plan/medications", new JsonObject { ["input"] = NewMedication() }),
            "contact" => ("contacts", NewContact()),
            "shift" => ("shifts", NewShift(caregiverId, Local(4, 8), Local(4, 16))),
            "series" => ("shifts", NewShift(caregiverId, Local(4, 8), Local(4, 16), Daily)),
            _ => ("invitations", NewInvitation()),
        };
        body["id"] = id;
        return (Route(patientId, resource), body);
    }
}
