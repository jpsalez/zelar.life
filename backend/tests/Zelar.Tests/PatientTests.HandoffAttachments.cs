using System.Net;
using System.Net.Http.Headers;
using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using Zelar.Api.Common;
using Zelar.Api.Data;
using Zelar.Api.Modules.Handoff;
using Zelar.Api.Modules.Shifts;

namespace Zelar.Tests;

public sealed partial class PatientTests
{
    [Fact]
    public async Task Audio_vai_com_a_passagem_e_so_quem_a_ve_ouve()
    {
        var care = await CareAsync();
        var audioId = Guid.CreateVersion7();
        var created = await PutAudioAsync(care.Caregiver, care, audioId);
        var repeated = await PutAudioAsync(care.Caregiver, care, audioId);

        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        Assert.Equal(HttpStatusCode.OK, repeated.StatusCode);
        var audio = await ReadAsync(created);
        Assert.Equal(audio.ToJsonString(), (await ReadAsync(repeated)).ToJsonString());
        Assert.Equal(12, audio["seconds"]!.GetValue<int>());
        Assert.Single(FilesOf(care.PatientId));
        await AssertErrorAsync(
            await PutAudioAsync(care.Owner, care, Guid.CreateVersion7()), HttpStatusCode.Forbidden, "forbidden");

        // Durante o turno, só o autor.
        AssertAudios(await GetAsync(care.Caregiver, Route(care.PatientId, "handoffs/draft")), audioId);
        Assert.Equal(HttpStatusCode.OK, (await AudioAsync(care.Caregiver, care.PatientId, audioId)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await AudioAsync(care.Owner, care.PatientId, audioId)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await AudioAsync(care.Next, care.PatientId, audioId)).StatusCode);

        var ended = await ReadAsync(await EndAsync(care, NewEnd()));
        AssertAudios(ended["handoff"]!, audioId);
        Assert.Equal(HttpStatusCode.NotFound, (await AudioAsync(care.Next, care.PatientId, audioId)).StatusCode);
        await ReadAsync(await StartShiftAsync(care.Next, care.PatientId, NewStart()));

        var received = await ToReceiveAsync(care.Next, care.PatientId);
        AssertAudios(received, audioId);
        AssertAudios(await GetAsync(care.Owner, Route(care.PatientId, $"handoffs/{Id(received)}")), audioId);
        AssertAudios((await GetAsync(care.Owner, Route(care.PatientId, "handoffs")))["items"]![0]!, audioId);
        var synced = await GetAsync(care.Next, $"/api/v1/sync/changes?patientId={care.PatientId}");
        AssertAudios(synced["handoffs"]![0]!, audioId);
        var export = await GetAsync(care.Owner, Route(care.PatientId, "export"));
        AssertAudios(export["handoffs"]![0]!["handoff"]!, audioId);
        var response = await AudioAsync(care.Next, care.PatientId, audioId);
        Assert.Equal("audio/webm", response.Content.Headers.ContentType!.MediaType);
        Assert.Equal(Webm, await response.Content.ReadAsByteArrayAsync(Cancellation));
        Assert.Equal("no-store, private", response.Headers.CacheControl!.ToString());
        Assert.Equal("nosniff", Assert.Single(response.Headers.GetValues("X-Content-Type-Options")));

        // Encerrado o turno, não entra nem sai nada; o reenvio só confirma o que já entrou.
        await AssertErrorAsync(
            await PutAudioAsync(care.Caregiver, care, Guid.CreateVersion7()), HttpStatusCode.Conflict,
            "shift_not_active");
        await AssertErrorAsync(
            await DeleteAudioAsync(care, audioId), HttpStatusCode.Conflict, "shift_not_active");
        Assert.Equal(HttpStatusCode.OK, (await PutAudioAsync(care.Caregiver, care, audioId)).StatusCode);
    }

    [Fact]
    public async Task Outro_paciente_nao_ouve_o_audio()
    {
        var care = await CareAsync();
        var audioId = Guid.CreateVersion7();
        await ReadAsync(await PutAudioAsync(care.Caregiver, care, audioId));
        var (stranger, _) = await SignUpAsync();
        var otherId = await CreatePatientAsync(stranger);

        Assert.Equal(HttpStatusCode.NotFound, (await AudioAsync(stranger, otherId, audioId)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await AudioAsync(stranger, care.PatientId, audioId)).StatusCode);
    }

    [Fact]
    public async Task Audio_e_servido_por_partes()
    {
        var care = await CareAsync();
        var audioId = Guid.CreateVersion7();
        await ReadAsync(await PutAudioAsync(care.Caregiver, care, audioId));
        using var request = new HttpRequestMessage(
            HttpMethod.Get, Route(care.PatientId, $"handoff-audios/{audioId}"));
        request.Headers.Range = new RangeHeaderValue(2, 5);

        var response = await care.Caregiver.SendAsync(request, Cancellation);

        Assert.Equal(HttpStatusCode.PartialContent, response.StatusCode);
        Assert.Equal(Webm[2..6], await response.Content.ReadAsByteArrayAsync(Cancellation));
    }

    [Fact]
    public async Task Audio_invalido_e_o_sexto_sao_recusados()
    {
        var care = await CareAsync();

        await AssertErrorAsync(
            await PutAudioAsync(care.Caregiver, care, Guid.CreateVersion7(), content: [1, 2, 3]),
            HttpStatusCode.BadRequest, "validation");
        foreach (var seconds in (int[])[0, 121])
        {
            await AssertErrorAsync(
                await PutAudioAsync(care.Caregiver, care, Guid.CreateVersion7(), seconds),
                HttpStatusCode.BadRequest, "validation");
        }

        await AssertErrorAsync(
            await PutAudioAsync(
                care.Caregiver, care, Guid.CreateVersion7(), content: new byte[(10 * 1024 * 1024) + 1]),
            HttpStatusCode.RequestEntityTooLarge, "payload_too_large");
        var ids = Enumerable.Range(0, 5).Select(_ => Guid.CreateVersion7()).ToArray();
        foreach (var id in ids)
        {
            await ReadAsync(await PutAudioAsync(care.Caregiver, care, id));
        }

        await AssertErrorAsync(
            await PutAudioAsync(care.Caregiver, care, Guid.CreateVersion7()), HttpStatusCode.Conflict,
            "audio_limit");
        for (var attempt = 0; attempt < 2; attempt++)
        {
            Assert.Equal(HttpStatusCode.NoContent, (await DeleteAudioAsync(care, ids[0])).StatusCode);
        }

        Assert.Equal(4, FilesOf(care.PatientId).Length);
        Assert.Equal(HttpStatusCode.NotFound, (await AudioAsync(care.Caregiver, care.PatientId, ids[0])).StatusCode);
        await ReadAsync(await PutAudioAsync(care.Caregiver, care, Guid.CreateVersion7()));
    }

    [Fact]
    public async Task Consentimento_de_fotos_nao_apaga_audio_e_o_geral_so_impede_o_novo()
    {
        var care = await CareAsync();
        var audioId = Guid.CreateVersion7();
        await ReadAsync(await PutAudioAsync(care.Caregiver, care, audioId));

        await SetPhotosConsentAsync(care.Owner, care.PatientId, PhotosOff);
        await care.Owner.PostAsync(Route(care.PatientId, "consent/revoke"), null, Cancellation);

        Assert.Equal(HttpStatusCode.OK, (await AudioAsync(care.Caregiver, care.PatientId, audioId)).StatusCode);
        await AssertErrorAsync(
            await PutAudioAsync(care.Caregiver, care, Guid.CreateVersion7()), HttpStatusCode.Conflict,
            "consent_required");
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Fim_automatico_ou_pelo_responsavel_leva_audios_e_observacoes(bool bySystem)
    {
        var care = await CareAsync();
        var audioId = Guid.CreateVersion7();
        await ReadAsync(await PutAudioAsync(care.Caregiver, care, audioId));
        await AddNoteAsync(care, "Comeu pouco");
        if (bySystem)
        {
            var evening = _clock.Now;
            _clock.Now = evening.AddDays(1);
            await RunJobsAsync();
            _clock.Now = evening;
        }
        else
        {
            await ReadAsync(await EndShiftAsync(care.Owner, care.PatientId, care.Shift, NewEnd()));
        }

        var first = Assert.Single(
            (await GetAsync(care.Owner, Route(care.PatientId, "handoffs")))["items"]!.AsArray())!;
        AssertAudios(first, audioId);
        Assert.Equal("Comeu pouco", Text(Assert.Single(first["notes"]!.AsArray())!, "text"));
        if (bySystem)
        {
            // O fim real que chega depois não perde nada.
            var ended = await ReadAsync(await EndAsync(care, NewEnd(note: "Até amanhã")));
            AssertAudios(ended["handoff"]!, audioId);
            Assert.Single(ended["handoff"]!["notes"]!.AsArray());
        }
    }

    [Fact]
    public async Task Observacao_de_texto_tem_limites_e_so_sai_durante_o_turno()
    {
        var care = await CareAsync();
        await Assert.ThrowsAsync<ApiError>(() => AddNoteAsync(care, new string('a', 1001)));
        await Assert.ThrowsAsync<ApiError>(() => AddNoteAsync(care, "  "));
        var noteId = await AddNoteAsync(care, "Dormiu à tarde");
        for (var count = 1; count < 20; count++)
        {
            await AddNoteAsync(care, "Outra");
        }

        var limit = await Assert.ThrowsAsync<ApiError>(() => AddNoteAsync(care, "A mais"));
        Assert.Equal("note_limit", limit.Code);
        var route = Route(care.PatientId, $"shifts/{Id(care.Shift)}/notes/{noteId}");
        await AssertErrorAsync(
            await care.Owner.DeleteAsync(route, Cancellation), HttpStatusCode.Forbidden, "forbidden");
        for (var attempt = 0; attempt < 2; attempt++)
        {
            Assert.Equal(HttpStatusCode.NoContent, (await care.Caregiver.DeleteAsync(route, Cancellation)).StatusCode);
        }

        var draft = await GetAsync(care.Caregiver, Route(care.PatientId, "handoffs/draft"));
        Assert.Equal(19, draft["notes"]!.AsArray().Count);
        var other = Id(draft["notes"]![0]!);
        await ReadAsync(await EndAsync(care, NewEnd()));
        await AssertErrorAsync(
            await care.Caregiver.DeleteAsync(
                Route(care.PatientId, $"shifts/{Id(care.Shift)}/notes/{other}"), Cancellation),
            HttpStatusCode.Conflict, "shift_not_active");
        var error = await Assert.ThrowsAsync<ApiError>(() => AddNoteAsync(care, "Tarde demais"));
        Assert.Equal("shift_not_active", error.Code);
    }

    private static void AssertAudios(JsonNode handoff, Guid audioId) =>
        Assert.Equal(audioId, Id(Assert.Single(handoff["audios"]!.AsArray())!));

    private Task<HttpResponseMessage> PutAudioAsync(
        HttpClient client, Care care, Guid audioId, int seconds = 12, byte[]? content = null) =>
        client.PutAsync(
            Route(care.PatientId, $"shifts/{Id(care.Shift)}/audios/{audioId}"),
            new MultipartFormDataContent
            {
                { new ByteArrayContent(content ?? Webm), "audio", "nota.webm" },
                { new StringContent(seconds.ToString()), "seconds" },
                { new StringContent(_clock.Now.ToString("O")), "createdAt" },
            },
            Cancellation);

    private static Task<HttpResponseMessage> AudioAsync(HttpClient client, Guid patientId, Guid audioId) =>
        client.GetAsync(Route(patientId, $"handoff-audios/{audioId}"), Cancellation);

    private static Task<HttpResponseMessage> DeleteAudioAsync(Care care, Guid audioId) =>
        care.Caregiver.DeleteAsync(Route(care.PatientId, $"shifts/{Id(care.Shift)}/audios/{audioId}"), Cancellation);

    private async Task<Guid> AddNoteAsync(Care care, string text)
    {
        var noteId = Guid.CreateVersion7();
        await UsingDatabaseAsync(async database =>
        {
            var shift = await database.Shifts.SingleAsync(entity => entity.Id == Id(care.Shift), Cancellation);
            await HandoffNoteRules.AddAsync(database, shift, text, noteId, _clock.Now, Cancellation);
            await database.SaveChangesAsync(Cancellation);
        });
        return noteId;
    }
}
