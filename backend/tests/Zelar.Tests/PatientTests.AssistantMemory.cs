using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;

namespace Zelar.Tests;

/// <summary>O que o assistente guarda do "Jeito dela".</summary>
public sealed partial class PatientTests
{
    [Fact]
    public async Task C8_P6_So_o_responsavel_edita_a_memoria_e_os_demais_leem()
    {
        var team = await TeamAsync();

        var saved = await ReadAsync(await PutMemoryAsync(team.Owner, team.PatientId, "Gosta de rádio", 0));

        Assert.Equal("Gosta de rádio", Text(saved, "text"));
        foreach (var client in new[] { team.Caregiver, team.Family })
        {
            Assert.Equal("Gosta de rádio", Text(await MemoryAsync(client, team.PatientId), "text"));
            await AssertErrorAsync(
                await PutMemoryAsync(client, team.PatientId, "outro", Version(saved)),
                HttpStatusCode.Forbidden, "forbidden");
        }

        var (outsider, _) = await SignUpAsync();
        await AssertErrorAsync(
            await outsider.GetAsync(Route(team.PatientId, "memory"), Cancellation),
            HttpStatusCode.NotFound, "not_found");
        var run = await RunToolAsync(team.Caregiver, team.PatientId, "get_patient_summary", "{}");
        Assert.Equal("Gosta de rádio", Text(run.Json, "memory"));
        var export = await GetAsync(team.Owner, Route(team.PatientId, "export"));
        Assert.Equal("Gosta de rádio", Text(export, "memory"));
    }

    [Fact]
    public async Task Memoria_confere_a_versao_aceita_reenvio_e_texto_vazio_apaga()
    {
        var team = await TeamAsync();
        var first = await ReadAsync(await PutMemoryAsync(team.Owner, team.PatientId, "um", 0));

        var resent = await ReadAsync(await PutMemoryAsync(team.Owner, team.PatientId, "um", 0));
        await AssertErrorAsync(
            await PutMemoryAsync(team.Owner, team.PatientId, "dois", 0), HttpStatusCode.Conflict, "conflict");
        var erased = await ReadAsync(await PutMemoryAsync(team.Owner, team.PatientId, " ", Version(first)));

        Assert.Equal(first.ToJsonString(), resent.ToJsonString());
        Assert.Equal(("", 0u), (Text(erased, "text"), Version(erased)));
        Assert.Equal("", Text(await MemoryAsync(team.Owner, team.PatientId), "text"));
    }

    [Fact]
    public async Task C1_5_Memoria_longa_ou_sem_consentimento_nao_grava()
    {
        var team = await TeamAsync();

        await AssertErrorAsync(
            await PutMemoryAsync(team.Owner, team.PatientId, new string('a', 2001), 0),
            HttpStatusCode.BadRequest, "validation");
        await team.Owner.PostAsync($"{Route(team.PatientId, "consent")}/revoke", null, Cancellation);
        await AssertErrorAsync(
            await PutMemoryAsync(team.Owner, team.PatientId, "um", 0),
            HttpStatusCode.Conflict, "consent_required");
    }

    [Fact]
    public async Task C8_P6_Memoria_pode_ser_apagada_sem_consentimento()
    {
        var team = await TeamAsync();
        var saved = await ReadAsync(await PutMemoryAsync(team.Owner, team.PatientId, "um", 0));
        await team.Owner.PostAsync($"{Route(team.PatientId, "consent")}/revoke", null, Cancellation);

        var erased = await ReadAsync(await PutMemoryAsync(team.Owner, team.PatientId, "", Version(saved)));

        Assert.Equal("", Text(erased, "text"));
        Assert.Equal("", Text(await MemoryAsync(team.Owner, team.PatientId), "text"));
    }

    private static uint Version(JsonNode memory) => memory["version"]!.GetValue<uint>();

    private static Task<JsonNode> MemoryAsync(HttpClient client, Guid patientId) =>
        GetAsync(client, Route(patientId, "memory"));

    private static Task<HttpResponseMessage> PutMemoryAsync(
        HttpClient client, Guid patientId, string text, uint version) =>
        client.PutAsJsonAsync(Route(patientId, "memory"), new { text, version }, Cancellation);
}
