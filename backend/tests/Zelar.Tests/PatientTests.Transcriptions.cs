using System.Net;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Zelar.Api.Common;
using Zelar.Api.Modules.Assistant;
using Zelar.Api.Modules.Team;

namespace Zelar.Tests;

/// <summary>Voz para texto (5.7): o texto volta para a pessoa revisar, e nem ele nem o áudio são guardados.</summary>
public sealed partial class PatientTests
{
    private static readonly byte[] Webm = [0x1A, 0x45, 0xDF, 0xA3, 0x9F, 0x42, 0x86, 0x81, 1];

    [Theory]
    [InlineData(Role.Responsible)]
    [InlineData(Role.Caregiver)]
    [InlineData(Role.Family)]
    public async Task C3_Todos_os_papeis_ditam_e_recebem_o_texto(Role role)
    {
        var (owner, _) = await SignUpAsync();
        var patientId = await CreatePatientAsync(owner);
        var (member, userId) = await SignUpAsync();
        await AddMemberAsync(userId, patientId, role);

        var reply = await ReadAsync(await TranscribeAsync(member, patientId, Webm));

        Assert.Equal(ScriptedTranscriber.Heard, Text(reply, "text"));
        Assert.Equal(Webm, Assert.Single(_transcriber.Received).Audio);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task C1_7_Nao_membro_e_ex_membro_nao_ditam(bool removed)
    {
        var (owner, _) = await SignUpAsync();
        var patientId = await CreatePatientAsync(owner);
        var (other, userId) = await SignUpAsync();
        if (removed)
        {
            await AddMemberAsync(userId, patientId, Role.Responsible, removedAt: _clock.Now);
        }

        await AssertErrorAsync(
            await TranscribeAsync(other, patientId, Webm), HttpStatusCode.NotFound, "not_found");

        Assert.Empty(_transcriber.Received);
    }

    [Fact]
    public async Task C1_6_Sem_consentimento_o_audio_nao_vai_ao_transcritor()
    {
        var (owner, _) = await SignUpAsync();
        var patientId = await CreatePatientAsync(owner);
        await SetPhotosConsentAsync(owner, patientId, """{"aiProcessing": false, "photos": true}""");

        await AssertErrorAsync(
            await TranscribeAsync(owner, patientId, Webm), HttpStatusCode.Conflict, "ai_consent_required");
        await owner.PostAsync(Route(patientId, "consent/revoke"), null, Cancellation);
        await AssertErrorAsync(
            await TranscribeAsync(owner, patientId, Webm), HttpStatusCode.Conflict, "consent_required");

        Assert.Empty(_transcriber.Received);
    }

    [Theory]
    [InlineData("1A45DFA39F428681", "audio/webm")]
    [InlineData("4F67675300020000", "audio/ogg")]
    [InlineData("000000206674797069736F35", "audio/mp4")]
    public async Task O_formato_vem_do_conteudo_e_nao_do_tipo_declarado(string content, string mimeType)
    {
        var (owner, _) = await SignUpAsync();
        var patientId = await CreatePatientAsync(owner);

        await ReadAsync(await TranscribeAsync(owner, patientId, Convert.FromHexString(content)));

        Assert.Equal(mimeType, Assert.Single(_transcriber.Received).MimeType);
    }

    [Theory]
    [InlineData("text", HttpStatusCode.BadRequest)]
    [InlineData("short", HttpStatusCode.BadRequest)]
    [InlineData("empty", HttpStatusCode.BadRequest)]
    [InlineData("otherField", HttpStatusCode.BadRequest)]
    [InlineData("twoFiles", HttpStatusCode.BadRequest)]
    [InlineData("noFile", HttpStatusCode.BadRequest)]
    [InlineData("notMultipart", HttpStatusCode.UnsupportedMediaType)]
    public async Task Envio_invalido_e_recusado_sem_ir_ao_transcritor(string problem, HttpStatusCode status)
    {
        var (owner, _) = await SignUpAsync();
        var patientId = await CreatePatientAsync(owner);
        HttpContent body = problem switch
        {
            "text" => Audio("RIFF....WAVE"u8.ToArray()),
            "short" => Audio([0x1A, 0x45]),
            "empty" => Audio([]),
            "otherField" => Audio(Webm, "file"),
            "twoFiles" => new MultipartFormDataContent
            {
                { new ByteArrayContent(Webm), "audio", "a.webm" },
                { new ByteArrayContent(Webm), "audio", "b.webm" },
            },
            "noFile" => new MultipartFormDataContent { { new StringContent("oi"), "audio" } },
            _ => new StringContent("""{"audio": "x"}""", Encoding.UTF8, "application/json"),
        };

        var response = await owner.PostAsync(Route(patientId, "transcriptions"), body, Cancellation);

        await AssertErrorAsync(response, status, "validation");
        Assert.Empty(_transcriber.Received);
    }

    [Theory]
    [InlineData(0, HttpStatusCode.OK)]
    [InlineData(1, HttpStatusCode.RequestEntityTooLarge)]
    public async Task Audio_vai_ate_10_MB(int extra, HttpStatusCode status)
    {
        var (owner, _) = await SignUpAsync();
        var patientId = await CreatePatientAsync(owner);
        var audio = new byte[(10 * 1024 * 1024) + extra];
        Webm.CopyTo(audio, 0);

        var response = await TranscribeAsync(owner, patientId, audio);

        Assert.Equal(status, response.StatusCode);
        if (status != HttpStatusCode.OK)
        {
            await AssertErrorAsync(response, status, "payload_too_large");
        }
    }

    [Theory]
    [InlineData("failure")]
    [InlineData("canceled")]
    [InlineData("blank")]
    [InlineData("noise")]
    public async Task Falha_do_transcritor_vira_503_sem_detalhe(string failure)
    {
        var (owner, _) = await SignUpAsync();
        var patientId = await CreatePatientAsync(owner);
        if (failure == "blank")
        {
            _transcriber.Say("   ");
        }
        else if (failure == "noise")
        {
            _transcriber.Say(" [Som de chuva] [inaudível]\n");
        }
        else
        {
            _transcriber.Fail(failure == "canceled"
                ? new OperationCanceledException("segredo dito")
                : new InvalidOperationException("segredo dito"));
        }

        var problem = await AssertErrorAsync(
            await TranscribeAsync(owner, patientId, Webm), HttpStatusCode.ServiceUnavailable,
            "transcription_failed");

        Assert.DoesNotContain("segredo", problem.GetRawText());
        Assert.DoesNotContain(_logs.Lines, line => line.Contains("segredo"));
    }

    [Fact]
    public async Task Transcritor_que_nao_responde_estoura_o_prazo()
    {
        var (owner, _) = await SignUpAsync();
        var patientId = await CreatePatientAsync(owner);
        _transcriber.Answer = _ => new TaskCompletionSource<string>().Task;
        var sending = TranscribeAsync(owner, patientId, Webm);
        await UntilAsync(() => _transcriber.Received.Count == 1);

        _clock.ExpireLastTimer();

        await AssertErrorAsync(await sending, HttpStatusCode.ServiceUnavailable, "transcription_failed");
    }

    [Fact]
    public async Task Texto_volta_aparado_e_no_tamanho_de_uma_mensagem()
    {
        var (owner, _) = await SignUpAsync();
        var patientId = await CreatePatientAsync(owner);
        _transcriber.Say($"  {new string('a', 5000)}  ");

        var reply = await ReadAsync(await TranscribeAsync(owner, patientId, Webm));

        Assert.Equal(new string('a', 4000), Text(reply, "text"));
    }

    [Fact]
    public async Task Texto_volta_sem_caractere_nulo_e_pode_ser_enviado()
    {
        var (owner, _) = await SignUpAsync();
        var patientId = await CreatePatientAsync(owner);
        _transcriber.Say("\0 comeu\0 bem \0");

        var text = Text(await ReadAsync(await TranscribeAsync(owner, patientId, Webm)), "text");

        Assert.Equal("comeu bem", text);
        await ReadAsync(await SendAsync(owner, patientId, text));
    }

    [Fact]
    public async Task Ditado_conserta_o_nome_do_remedio_do_plano()
    {
        var (owner, _) = await SignUpAsync();
        var patientId = await CreatePatientAsync(owner);
        await AddItemAsync(owner, patientId, "medications", NewMedication());
        _transcriber.Say("Deilôs Artana às 8 da manhã, [inaudível]. [Som de chuva]");

        var text = Text(await ReadAsync(await TranscribeAsync(owner, patientId, Webm)), "text");

        Assert.Equal("Dei Losartana às 8 da manhã, [inaudível].", text);
    }

    [Fact]
    public async Task C8_P15_Ditado_tem_limite_diario_proprio()
    {
        var (owner, _) = await SignUpAsync();
        var patientId = await CreatePatientAsync(owner);
        // Nos testes o limite é de 5 ditados por dia.
        const int calls = 5 * TranscriptionLimiter.PartsPerDictation;
        for (var call = 0; call < calls; call++)
        {
            await ReadAsync(await TranscribeAsync(owner, patientId, Webm));
        }

        await AssertErrorAsync(
            await TranscribeAsync(owner, patientId, Webm), HttpStatusCode.TooManyRequests, "rate_limited");
        Assert.Equal(calls, _transcriber.Received.Count);
        await ReadAsync(await SendAsync(owner, patientId, "como foi ontem?"));
        _clock.Now = _clock.Now.AddDays(1);
        await SignInAsync(owner, _accounts.Single(account => account.Client == owner).Email);
        await ReadAsync(await TranscribeAsync(owner, patientId, Webm));
    }

    /// <summary>Contrato 7.1: a regra dos termos graves vale quando a pessoa envia, não quando dita.</summary>
    [Fact]
    public async Task C8_1_Texto_ditado_so_vale_quando_enviado_ao_chat()
    {
        var (owner, _) = await SignUpAsync();
        var patientId = await CreatePatientAsync(owner);
        _transcriber.Say("Ela caiu no banheiro");

        var text = Text(await ReadAsync(await TranscribeAsync(owner, patientId, Webm)), "text");

        await AssertEmergenciesAsync(0, notices: 0);
        await UsingDatabaseAsync(async database =>
            Assert.Empty(await database.AssistantMessages.ToListAsync(Cancellation)));
        Assert.NotNull((await ReadAsync(await SendAsync(owner, patientId, text)))["emergency"]);
    }

    [Fact]
    public async Task C8_9_Audio_e_texto_nao_vao_para_o_disco_nem_para_o_log()
    {
        var (owner, _) = await SignUpAsync();
        var patientId = await CreatePatientAsync(owner);
        var marker = Guid.NewGuid().ToString("N");
        // Acima dos 64 KB que o formulário deixa em memória por padrão.
        byte[] audio = [.. Webm, .. new byte[200_000], .. Encoding.ASCII.GetBytes(marker)];
        var held = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
        _transcriber.Answer = _ => held.Task;
        var files = Directory.GetFiles(_filesPath, "*", SearchOption.AllDirectories).Length;
        var sending = TranscribeAsync(owner, patientId, audio);
        await UntilAsync(() => _transcriber.Received.Count == 1);

        var temporary = Environment.GetEnvironmentVariable("ASPNETCORE_TEMP") ?? Path.GetTempPath();
        var onDisk = Directory.GetFiles(temporary, "ASPNETCORE_*").Any(file => Contains(file, marker));
        held.SetResult($"texto {marker}");
        await ReadAsync(await sending);

        Assert.False(onDisk);
        Assert.Equal(files, Directory.GetFiles(_filesPath, "*", SearchOption.AllDirectories).Length);
        Assert.DoesNotContain(_logs.Lines, line => line.Contains(marker));
    }

    [Fact]
    public async Task Transcritor_falso_diz_que_e_simulado_e_loga_so_tamanho_e_tipo()
    {
        using var factory = LoggerFactory.Create(logging => logging.AddProvider(_logs));
        var fake = new FakeTranscriber(factory.CreateLogger<FakeTranscriber>());

        var text = await fake.TranscribeAsync(new MemoryStream(Webm), "audio/webm", 4, Cancellation);

        Assert.Contains("simulado", text);
        Assert.Equal("Transcrição simulada: 9 bytes de audio/webm ", Assert.Single(_logs.Lines));
    }

    private static Task<HttpResponseMessage> TranscribeAsync(HttpClient client, Guid patientId, byte[] audio) =>
        client.PostAsync(Route(patientId, "transcriptions"), Audio(audio), Cancellation);

    private static MultipartFormDataContent Audio(byte[] content, string field = "audio") =>
        new() { { new ByteArrayContent(content), field, "fala.webm" } };
}
