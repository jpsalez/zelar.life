using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using Zelar.Api.Modules.Team;

namespace Zelar.Tests;

public sealed partial class PatientTests
{
    [Fact]
    public async Task C2_6_Confirmacao_unica_vale_nos_tres_lugares()
    {
        var care = await CareAsync();
        var versionId = await ChangeStrengthAsync(care);
        await ReadAsync(await EndAsync(care, NewEnd()));
        Assert.Equal(versionId, await UnseenChangeAsync(care.Caregiver, care.PatientId));

        var first = await SeeChangeAsync(care.Caregiver, care.PatientId, versionId);
        var second = await SeeChangeAsync(care.Caregiver, care.PatientId, versionId);
        var queued = await SendAsync(care.Caregiver, HandoffItem(
            care.PatientId, new() { ["versionId"] = versionId, ["seenAt"] = _clock.Now }));

        Assert.Equal(HttpStatusCode.NoContent, first.StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, second.StatusCode);
        Assert.Equal("duplicate", Text(queued[0], "outcome"));
        Assert.Null(await UnseenChangeAsync(care.Caregiver, care.PatientId));
    }

    [Fact]
    public async Task C2_6_Li_e_assumo_marca_mudanca_de_medicacao()
    {
        var care = await CareAsync();
        var versionId = await ChangeStrengthAsync(care);
        await ReadAsync(await EndAsync(care, NewEnd()));
        await ReadAsync(await StartShiftAsync(care.Next, care.PatientId, NewStart()));
        var handoff = await ToReceiveAsync(care.Next, care.PatientId);
        Assert.Equal(versionId, await UnseenChangeAsync(care.Next, care.PatientId));

        await ReadHandoffAsync(care.Next, care, handoff);

        Assert.Null(await UnseenChangeAsync(care.Next, care.PatientId));
        var read = await ToReceiveAsync(care.Next, care.PatientId);
        Assert.All(read["planChanges"]!.AsArray(), change => Assert.NotNull(change!["seenAt"]));
        // A confirmação de uma pessoa não vale para outra.
        Assert.Equal(versionId, await UnseenChangeAsync(care.Caregiver, care.PatientId));
    }

    [Fact]
    public async Task C5_1_Familiar_sem_turno_nao_ve_passagens_e_quem_nao_e_membro_recebe_404()
    {
        var care = await CareAsync();
        var handoff = (await ReadAsync(await EndAsync(care, NewEnd())))["handoff"]!;
        var (family, familyId) = await SignUpAsync();
        await AddMemberAsync(familyId, care.PatientId, Role.Family);
        var (stranger, _) = await SignUpAsync();
        string[] routes = ["handoffs", "handoffs/to-receive", $"handoffs/{Id(handoff)}"];

        await AssertErrorAsync(
            await family.GetAsync(Route(care.PatientId, routes[0]), Cancellation), HttpStatusCode.Forbidden,
            "forbidden");
        await AssertErrorAsync(
            await family.GetAsync(Route(care.PatientId, routes[1]), Cancellation), HttpStatusCode.Forbidden,
            "forbidden");
        await AssertErrorAsync(
            await family.GetAsync(Route(care.PatientId, routes[2]), Cancellation), HttpStatusCode.NotFound,
            "not_found");
        await AssertErrorAsync(
            await family.GetAsync(Route(care.PatientId, "handoffs/draft"), Cancellation), HttpStatusCode.Conflict,
            "shift_not_active");
        await AssertErrorAsync(
            await ReadHandoffAsync(family, care, handoff), HttpStatusCode.Conflict, "shift_not_active");
        foreach (var route in routes.Append("handoffs/draft"))
        {
            await AssertErrorAsync(
                await stranger.GetAsync(Route(care.PatientId, route), Cancellation), HttpStatusCode.NotFound,
                "not_found");
        }

        await AssertErrorAsync(
            await ReadHandoffAsync(stranger, care, handoff), HttpStatusCode.NotFound, "not_found");
        await AssertErrorAsync(
            await SeeChangeAsync(stranger, care.PatientId, Guid.NewGuid()), HttpStatusCode.NotFound, "not_found");
        await AssertErrorAsync(
            await SeeChangeAsync(family, care.PatientId, Guid.NewGuid()), HttpStatusCode.Forbidden, "forbidden");
    }

    [Fact]
    public async Task Cuidador_ve_as_que_entregou_sem_o_resumo_original()
    {
        var care = await CareAsync();
        await ReadAsync(await EndAsync(care, NewEnd()));

        var delivered = await GetAsync(care.Caregiver, Route(care.PatientId, "handoffs"));
        var own = Assert.Single(delivered["items"]!.AsArray());
        var other = await GetAsync(care.Next, Route(care.PatientId, "handoffs"));

        Assert.Null(own!["originalSummary"]);
        Assert.Empty(other["items"]!.AsArray());
    }

    [Fact]
    public async Task C10_Encerramento_e_leitura_pela_fila_chegam_na_sincronizacao()
    {
        var care = await CareAsync();
        var end = NewEnd(note: "Pela fila");
        end["id"] = care.Shift["id"]!.DeepClone();
        var ended = await SendAsync(care.Caregiver, ShiftItem(care.PatientId, end, "update"));
        await ReadAsync(await StartShiftAsync(care.Next, care.PatientId, NewStart()));
        var read = new JsonObject { ["id"] = end["handoff"]!["id"]!.DeepClone(), ["readAt"] = _clock.Now };

        var results = await SendAsync(care.Next, HandoffItem(care.PatientId, read, "update"));
        var changes = await GetAsync(care.Next, Changes(care.PatientId));

        Assert.Equal("accepted", Text(ended[0], "outcome"));
        Assert.Equal("accepted", Text(results[0], "outcome"));
        var handoff = Assert.Single(changes["handoffs"]!.AsArray())!;
        Assert.Equal("Pela fila", Text(handoff, "note"));
        Assert.NotNull(handoff["readAt"]);
    }

    [Fact]
    public async Task Li_e_assumo_com_hora_de_um_turno_antigo_nao_abre_outra_passagem()
    {
        var care = await CareAsync();
        var (family, familyId) = await SignUpAsync();
        await AddMemberAsync(familyId, care.PatientId, Role.Family);
        var evening = _clock.Now;
        var past = evening.AddHours(-10);
        _clock.Now = past;
        var shift = await ReadAsync(await StartShiftAsync(family, care.PatientId, NewStart()));
        await ReadAsync(await EndShiftAsync(family, care.PatientId, shift, NewEnd()));
        _clock.Now = evening;
        var handoff = (await ReadAsync(await EndAsync(care, NewEnd(note: "Recado"))))["handoff"]!;

        var response = await family.PostAsJsonAsync(
            Route(care.PatientId, $"handoffs/{Id(handoff)}/read"), new { readAt = past }, Cancellation);

        await AssertErrorAsync(response, HttpStatusCode.NotFound, "not_found");
        await AssertErrorAsync(
            await family.GetAsync(Route(care.PatientId, $"handoffs/{Id(handoff)}"), Cancellation),
            HttpStatusCode.NotFound, "not_found");
    }

    [Theory]
    [InlineData(60)]
    [InlineData(-60)]
    public async Task C10_3_Li_e_assumo_com_o_relogio_errado_e_aceito(int minutesOff)
    {
        var care = await CareAsync();
        var handoff = (await ReadAsync(await EndAsync(care, NewEnd())))["handoff"]!;
        var deviceNow = _clock.Now.AddMinutes(minutesOff);
        var start = NewStart();
        start["startedAt"] = deviceNow;
        start["createdAt"] = deviceNow;
        await ReadAsync(await StartShiftAsync(care.Next, care.PatientId, start));

        var response = await care.Next.PostAsJsonAsync(
            Route(care.PatientId, $"handoffs/{Id(handoff)}/read"), new { readAt = deviceNow }, Cancellation);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
    }

    [Fact]
    public async Task Passagem_que_chega_atrasada_nao_recusa_a_leitura_da_anterior()
    {
        var care = await CareAsync();
        var older = (await ReadAsync(await EndAsync(care, NewEnd())))["handoff"]!;
        var shift = await ReadAsync(await StartShiftAsync(care.Owner, care.PatientId, NewStart()));
        _clock.Now = _clock.Now.AddMinutes(2);
        await ReadAsync(await StartShiftAsync(care.Next, care.PatientId, NewStart()));
        var read = new JsonObject { ["id"] = Id(older), ["readAt"] = _clock.Now };
        _clock.Now = _clock.Now.AddMinutes(2);
        var late = NewEnd();
        late["endedAt"] = _clock.Now.AddMinutes(-3);
        await ReadAsync(await EndShiftAsync(care.Owner, care.PatientId, shift, late));

        var results = await SendAsync(care.Next, HandoffItem(care.PatientId, read, "update"));

        Assert.Equal("accepted", Text(results[0], "outcome"));
    }

    [Fact]
    public async Task Li_e_assumo_so_vale_para_a_passagem_que_o_turno_recebeu()
    {
        var care = await CareAsync();
        var older = (await ReadAsync(await EndAsync(care, NewEnd())))["handoff"]!;
        _clock.Now = _clock.Now.AddMinutes(1);
        var shift = await ReadAsync(await StartShiftAsync(care.Owner, care.PatientId, NewStart()));
        await ReadAsync(await EndShiftAsync(care.Owner, care.PatientId, shift, NewEnd()));
        _clock.Now = _clock.Now.AddMinutes(1);
        await ReadAsync(await StartShiftAsync(care.Next, care.PatientId, NewStart()));

        var response = await ReadHandoffAsync(care.Next, care, older);

        await AssertErrorAsync(response, HttpStatusCode.NotFound, "not_found");
    }

    [Fact]
    public async Task C2_6_Li_e_assumo_enviado_depois_do_turno_ainda_confirma_a_mudanca()
    {
        var care = await CareAsync();
        await ChangeStrengthAsync(care);
        var handoff = (await ReadAsync(await EndAsync(care, NewEnd())))["handoff"]!;
        var shift = await ReadAsync(await StartShiftAsync(care.Next, care.PatientId, NewStart()));
        var read = new JsonObject { ["id"] = Id(handoff), ["readAt"] = _clock.Now.AddMinutes(5) };
        _clock.Now = _clock.Now.AddMinutes(10);
        await ReadAsync(await EndShiftAsync(care.Next, care.PatientId, shift, NewEnd()));

        var results = await SendAsync(care.Next, HandoffItem(care.PatientId, read, "update"));

        Assert.Equal("accepted", Text(results[0], "outcome"));
        Assert.Null(await UnseenChangeAsync(care.Next, care.PatientId));
    }

    [Fact]
    public async Task Passagem_antiga_mostra_so_as_mudancas_do_proprio_turno()
    {
        var care = await CareAsync();
        var first = await ChangeStrengthAsync(care);
        var older = (await ReadAsync(await EndAsync(care, NewEnd())))["handoff"]!;
        var shift = await ReadAsync(await StartShiftAsync(care.Next, care.PatientId, NewStart()));
        _clock.Now = _clock.Now.AddMinutes(5);
        var medication = (await GetAsync(care.Owner, Route(care.PatientId, "plan")))["medications"]![0]!;
        await ReadAsync(await PutItemAsync(
            care.Owner, care.PatientId, "medications", medication, NewMedication(strength: "200 mg")));
        await ReadAsync(await EndShiftAsync(care.Next, care.PatientId, shift, NewEnd()));

        var history = await GetAsync(care.Owner, Route(care.PatientId, $"handoffs/{Id(older)}"));

        Assert.Equal([first], history["planChanges"]!.AsArray().Select(change => Id(change!)));
    }

    private Task<HttpResponseMessage> SeeChangeAsync(HttpClient client, Guid patientId, Guid versionId) =>
        client.PostAsJsonAsync(
            Route(patientId, $"plan-changes/{versionId}/seen"), new { seenAt = _clock.Now }, Cancellation);

    private static async Task<Guid?> UnseenChangeAsync(HttpClient client, Guid patientId) =>
        (await GetAsync(client, Route(patientId, "plan")))["medications"]![0]!["unseenChangeId"]?.GetValue<Guid>();

    private static JsonObject HandoffItem(Guid patientId, JsonObject payload, string operation = "create")
    {
        var item = Item(patientId, payload, operation);
        item["kind"] = "handoff";
        return item;
    }
}
