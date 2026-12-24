using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Zelar.Api.Common;
using Zelar.Api.Jobs;
using Zelar.Api.Modules.Records;
using Zelar.Api.Modules.Team;

namespace Zelar.Tests;

public sealed partial class PatientTests
{
    private const string PhotosOn = """{"aiProcessing": false, "photos": true}""";
    private const string PhotosOff = """{"aiProcessing": false, "photos": false}""";

    private static readonly byte[] Jpeg = [0xFF, 0xD8, 0xFF, 0xDA, 0, 2, 0x12, 0x34, 0xFF, 0xD9];

    [Fact]
    public async Task C1_6_Sem_consentimento_de_fotos_nao_entra()
    {
        var (owner, _) = await SignUpAsync();
        var patientId = await CreatePatientAsync(owner);
        var record = await ReadAsync(await PostRecordAsync(owner, patientId, NewRecord()));

        await SetPhotosConsentAsync(owner, patientId, PhotosOff);
        await AssertErrorAsync(
            await PutPhotoAsync(owner, patientId, record), HttpStatusCode.Conflict, "photos_consent_required");
        await owner.PostAsync(Route(patientId, "consent/revoke"), null, Cancellation);
        await AssertErrorAsync(
            await PutPhotoAsync(owner, patientId, record), HttpStatusCode.Conflict, "consent_required");
    }

    [Theory]
    [InlineData(Role.Responsible)]
    [InlineData(Role.Caregiver)]
    public async Task C3_9_Cuidador_ve_todas(Role role)
    {
        var (owner, patientId, record) = await PhotoRecordAsync();
        var photo = await UploadAsync(owner, patientId, record);
        var (member, userId) = await SignUpAsync();
        await AddMemberAsync(userId, patientId, role);

        var response = await DownloadAsync(member, patientId, photo);

        Assert.Equal("image/jpeg", response.Content.Headers.ContentType!.MediaType);
        Assert.Equal(Jpeg, await response.Content.ReadAsByteArrayAsync(Cancellation));
        Assert.Equal("no-store, private", response.Headers.CacheControl!.ToString());
        Assert.Equal("nosniff", Assert.Single(response.Headers.GetValues("X-Content-Type-Options")));
        var read = await GetAsync(member, Route(patientId, $"records/{record["id"]}"));
        Assert.Equal(Text(photo, "id"), Assert.Single(read["photoIds"]!.AsArray())!.GetValue<string>());
    }

    [Fact]
    public async Task C3_9_Familiar_ve_so_as_suas()
    {
        var (owner, patientId, record) = await PhotoRecordAsync();
        var fromOwner = await UploadAsync(owner, patientId, record);
        var (family, userId) = await SignUpAsync();
        await AddMemberAsync(userId, patientId, Role.Family);
        var ownRecord = await ReadAsync(await PostRecordAsync(family, patientId, NewRecord()));
        var own = await UploadAsync(family, patientId, ownRecord);

        await AssertErrorAsync(
            await DownloadAsync(family, patientId, fromOwner), HttpStatusCode.Forbidden, "forbidden");
        Assert.Equal(HttpStatusCode.OK, (await DownloadAsync(family, patientId, own)).StatusCode);
        var read = await GetAsync(family, Route(patientId, $"records/{record["id"]}"));
        Assert.Empty(read["photoIds"]!.AsArray());
        var changes = await GetAsync(family, Changes(patientId));
        Assert.Equal(Text(own, "id"), Text(Assert.Single(changes["photos"]!.AsArray())!, "id"));
        Assert.Equal(2, (await GetAsync(owner, Changes(patientId)))["photos"]!.AsArray().Count);
    }

    [Fact]
    public async Task Reenvio_da_mesma_foto_nao_duplica_e_o_id_nao_vale_em_outro_registro()
    {
        var (owner, patientId, record) = await PhotoRecordAsync();
        var photoId = Guid.CreateVersion7();
        var first = await ReadAsync(await PutPhotoAsync(owner, patientId, record, photoId));
        var other = await ReadAsync(await PostRecordAsync(owner, patientId, NewRecord()));

        var repeated = await PutPhotoAsync(owner, patientId, record, photoId);

        Assert.Equal(HttpStatusCode.OK, repeated.StatusCode);
        Assert.Equal(first.ToJsonString(), (await ReadAsync(repeated)).ToJsonString());
        await AssertErrorAsync(
            await PutPhotoAsync(owner, patientId, other, photoId), HttpStatusCode.Conflict, "id_in_use");
    }

    [Theory]
    [InlineData(new byte[] { 1, 2, 3 })]
    [InlineData(new byte[] { 0xFF, 0xD8, 0xFF, 0xE1, 0xFF, 0xFF })]
    public async Task Arquivo_que_nao_e_imagem_e_recusado(byte[] content)
    {
        var (owner, patientId, record) = await PhotoRecordAsync();

        await AssertErrorAsync(
            await PutPhotoAsync(owner, patientId, record, content: content), HttpStatusCode.Conflict, "photo_type");
    }

    [Fact]
    public async Task Foto_acima_do_tamanho_e_a_quinta_do_registro_sao_recusadas()
    {
        var (owner, patientId, record) = await PhotoRecordAsync();

        await AssertErrorAsync(
            await PutPhotoAsync(owner, patientId, record, content: new byte[(10 * 1024 * 1024) + 1]),
            HttpStatusCode.Conflict, "photo_too_large");
        for (var count = 0; count < 4; count++)
        {
            await UploadAsync(owner, patientId, record);
        }

        await AssertErrorAsync(
            await PutPhotoAsync(owner, patientId, record), HttpStatusCode.Conflict, "photo_limit");
    }

    [Fact]
    public async Task Nao_membro_recebe_404_e_quem_nao_e_o_autor_nao_anexa()
    {
        var (owner, patientId, record) = await PhotoRecordAsync();
        var photo = await UploadAsync(owner, patientId, record);
        var (stranger, _) = await SignUpAsync();
        var (caregiver, caregiverId) = await SignUpAsync();
        await AddMemberAsync(caregiverId, patientId, Role.Caregiver);

        foreach (var response in new[]
        {
            await PutPhotoAsync(stranger, patientId, record),
            await DownloadAsync(stranger, patientId, photo),
            await DeletePhotoAsync(stranger, patientId, photo),
        })
        {
            await AssertErrorAsync(response, HttpStatusCode.NotFound, "not_found");
        }

        await AssertErrorAsync(
            await PutPhotoAsync(caregiver, patientId, record), HttpStatusCode.Forbidden, "forbidden");
        await AssertErrorAsync(
            await DeletePhotoAsync(caregiver, patientId, photo), HttpStatusCode.Forbidden, "forbidden");
    }

    [Fact]
    public async Task Quem_enviou_apaga_ate_24h_e_o_arquivo_sai()
    {
        var (owner, patientId, record) = await PhotoRecordAsync();
        var email = $"{Guid.NewGuid():N}@exemplo.com";
        var (caregiver, caregiverId) = await SignUpAsync(email);
        await AddMemberAsync(caregiverId, patientId, Role.Caregiver);
        var own = await ReadAsync(await PostRecordAsync(caregiver, patientId, NewRecord()));
        var old = await UploadAsync(caregiver, patientId, own);
        var recent = await UploadAsync(caregiver, patientId, own);

        for (var attempt = 0; attempt < 2; attempt++)
        {
            Assert.Equal(HttpStatusCode.NoContent, (await DeletePhotoAsync(caregiver, patientId, recent)).StatusCode);
        }

        await AssertErrorAsync(await DownloadAsync(owner, patientId, recent), HttpStatusCode.NotFound, "not_found");
        _clock.Now += TimeSpan.FromHours(25);
        await SignInAsync(caregiver, email);
        await AssertErrorAsync(
            await DeletePhotoAsync(caregiver, patientId, old), HttpStatusCode.Conflict, "correction_window_closed");
        Assert.Equal([Path.Combine(patientId.ToString("N"), Guid.Parse(Text(old, "id")).ToString("N"))],
            FilesOf(patientId));
    }

    [Fact]
    public async Task Foto_de_registro_desfeito_nao_e_servida()
    {
        var (owner, patientId, record) = await PhotoRecordAsync();
        var photo = await UploadAsync(owner, patientId, record);

        await UndoRecordAsync(owner, patientId, record, _clock.Now);

        await AssertErrorAsync(await DownloadAsync(owner, patientId, photo), HttpStatusCode.NotFound, "not_found");
        var read = await GetAsync(owner, Route(patientId, $"records/{record["id"]}"));
        Assert.Empty(read["photoIds"]!.AsArray());
    }

    [Fact]
    public async Task Desmarcar_Fotos_apaga_e_revogar_nao()
    {
        var (owner, patientId, record) = await PhotoRecordAsync();
        var photo = await UploadAsync(owner, patientId, record);
        var cursor = Text(await GetAsync(owner, Changes(patientId)), "cursor");

        await owner.PostAsync(Route(patientId, "consent/revoke"), null, Cancellation);
        Assert.Single(FilesOf(patientId));
        await ReadAsync(await owner.PostAsJsonAsync(
            Route(patientId, "consent"), NewPatientConsent(photos: false), Cancellation));

        Assert.Empty(FilesOf(patientId));
        await AssertErrorAsync(await DownloadAsync(owner, patientId, photo), HttpStatusCode.NotFound, "not_found");
        var changed = (await GetAsync(owner, Changes(patientId, cursor)))["photos"]!.AsArray();
        Assert.NotNull(Assert.Single(changed)!["deletedAt"]);
    }

    [Fact]
    public async Task C9_5_Expurgo_apaga_os_arquivos()
    {
        var (owner, patientId, record) = await PhotoRecordAsync();
        await UploadAsync(owner, patientId, record);
        var (other, otherId, otherRecord) = await PhotoRecordAsync();
        await UploadAsync(other, otherId, otherRecord);
        await ReadAsync(await RequestDeletionAsync(owner, patientId));

        _clock.Now += TimeSpan.FromDays(7);
        await RunJobsAsync();

        Assert.Empty(FilesOf(patientId));
        Assert.Single(FilesOf(otherId));
        await UsingDatabaseAsync(async database =>
            Assert.False(await database.Photos.AnyAsync(photo => photo.PatientId == patientId, Cancellation)));
    }

    [Fact]
    public async Task Falha_ao_apagar_os_arquivos_de_um_paciente_nao_para_o_expurgo()
    {
        var (owner, _) = await SignUpAsync();
        Guid[] patientIds = [await CreatePatientAsync(owner), await CreatePatientAsync(owner)];
        foreach (var patientId in patientIds)
        {
            await ReadAsync(await RequestDeletionAsync(owner, patientId));
        }

        _clock.Now += TimeSpan.FromDays(7);
        var files = new FailingFileStore([.. patientIds.Select(Photo.FolderOf)]);
        await ActivatorUtilities.CreateInstance<ScheduledJobs>(_api.Services, files).RunAsync(Cancellation);

        await UsingDatabaseAsync(async database => Assert.Equal(
            1, await database.Patients.CountAsync(patient => patientIds.Contains(patient.Id), Cancellation)));
    }

    /// <summary>Falha sempre na primeira destas pastas que pedirem para apagar.</summary>
    private sealed class FailingFileStore(string[] folders) : IFileStore
    {
        private string? _failing;

        public void DeleteFolder(string folder)
        {
            if (folders.Contains(folder) && (_failing ??= folder) == folder)
            {
                throw new IOException();
            }
        }

        public Task SaveAsync(string key, byte[] content, CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public Stream OpenRead(string key) => throw new NotSupportedException();

        public void Delete(string key) => throw new NotSupportedException();
    }

    /// <summary>Paciente com fotos consentidas e um registro do responsável.</summary>
    private async Task<(HttpClient Owner, Guid PatientId, JsonNode Record)> PhotoRecordAsync()
    {
        var (owner, _) = await SignUpAsync();
        var patientId = await CreatePatientAsync(owner);
        await SetPhotosConsentAsync(owner, patientId, PhotosOn);
        return (owner, patientId, await ReadAsync(await PostRecordAsync(owner, patientId, NewRecord())));
    }

    private static object NewPatientConsent(bool photos) => new
    {
        givenAs = "patient",
        givenByName = "Dona Maria",
        healthData = true,
        aiProcessing = false,
        photos,
    };

    private static async Task SetPhotosConsentAsync(HttpClient client, Guid patientId, string choices) =>
        await ReadAsync(await client.PatchAsync(
            Route(patientId, "consent"),
            new StringContent(choices, new MediaTypeHeaderValue("application/json")), Cancellation));

    private Task<HttpResponseMessage> PutPhotoAsync(
        HttpClient client, Guid patientId, JsonNode record, Guid? photoId = null, byte[]? content = null) =>
        client.PutAsync(
            Route(patientId, $"records/{record["id"]}/photos/{photoId ?? Guid.CreateVersion7()}"),
            new MultipartFormDataContent
            {
                { new ByteArrayContent(content ?? Jpeg), "file", "lesao.jpg" },
                { new StringContent(_clock.Now.ToString("O")), "createdAt" },
            },
            Cancellation);

    private async Task<JsonNode> UploadAsync(HttpClient client, Guid patientId, JsonNode record)
    {
        var response = await PutPhotoAsync(client, patientId, record);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return await ReadAsync(response);
    }

    private static Task<HttpResponseMessage> DownloadAsync(HttpClient client, Guid patientId, JsonNode photo) =>
        client.GetAsync(Route(patientId, $"photos/{photo["id"]}"), Cancellation);

    private static Task<HttpResponseMessage> DeletePhotoAsync(HttpClient client, Guid patientId, JsonNode photo) =>
        client.DeleteAsync(Route(patientId, $"photos/{photo["id"]}"), Cancellation);

    private string[] FilesOf(Guid patientId)
    {
        var folder = Path.Combine(_filesPath, patientId.ToString("N"));
        return Directory.Exists(folder)
            ? [.. Directory.GetFiles(folder).Select(file => Path.GetRelativePath(_filesPath, file))]
            : [];
    }
}
