using System.Net;
using System.Text;

namespace Zelar.Tests;

/// <summary>Os tetos da leitura da receita e o que ela não pode deixar para trás.</summary>
public sealed partial class PatientTests
{
    [Fact]
    public async Task C8_P15_Leitura_conta_no_limite_diario_da_conversa()
    {
        var (owner, _) = await SignUpAsync();
        var patientId = await CreatePatientAsync(owner);
        // Nos testes o limite é de 5 por dia.
        for (var call = 0; call < 5; call++)
        {
            SayPrescription();
            await ReadAsync(await ReadPrescriptionAsync(owner, patientId));
        }

        await AssertErrorAsync(
            await ReadPrescriptionAsync(owner, patientId), HttpStatusCode.TooManyRequests, "rate_limited");
        await AssertErrorAsync(
            await SendAsync(owner, patientId, "como foi ontem?"), HttpStatusCode.TooManyRequests, "rate_limited");
    }

    [Theory]
    [InlineData(30, HttpStatusCode.OK)]
    [InlineData(31, HttpStatusCode.ServiceUnavailable)]
    public async Task Leitura_com_itens_demais_e_recusada_em_vez_de_cortada(int items, HttpStatusCode status)
    {
        var (owner, _) = await SignUpAsync();
        var patientId = await CreatePatientAsync(owner);
        SayPrescription([.. Enumerable.Repeat(Losartan, items)]);

        Assert.Equal(status, (await ReadPrescriptionAsync(owner, patientId)).StatusCode);
    }

    [Fact]
    public async Task A_foto_original_nao_vai_para_arquivo_temporario()
    {
        var (owner, _) = await SignUpAsync();
        var patientId = await CreatePatientAsync(owner);
        var marker = Guid.NewGuid().ToString("N");
        // Acima dos 64 KB que o formulário deixa em memória por padrão.
        byte[] photo = [.. PrescriptionPhoto(), .. new byte[200_000], .. Encoding.ASCII.GetBytes(marker)];
        var held = _model.Hold();
        var reading = ReadPrescriptionAsync(owner, patientId, photo);
        await UntilAsync(() => _model.Requests.Count == 1);

        var temporary = Environment.GetEnvironmentVariable("ASPNETCORE_TEMP") ?? Path.GetTempPath();
        var onDisk = Directory.GetFiles(temporary, "ASPNETCORE_*").Any(file => Contains(file, marker));
        held.SetResult(FakeAssistantModel.Response("end_turn", FakeAssistantModel.Text("""{"medications":[]}""")));
        await ReadAsync(await reading);

        Assert.False(onDisk);
    }

    /// <summary>Os pacientes são diferentes, então a trava de cada um não segura os outros.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task C8_P15_Limite_diario_vale_com_pedidos_simultaneos(bool chat)
    {
        var (owner, _) = await SignUpAsync();
        var patients = new List<Guid>();
        for (var patient = 0; patient < 8; patient++)
        {
            patients.Add(await CreatePatientAsync(owner));
        }

        // O chat só aceita um turno por conversa: um pedido por paciente.
        var requests = chat ? patients : [.. patients, .. patients, .. patients];
        foreach (var _ in requests)
        {
            SayPrescription();
        }

        var responses = await Task.WhenAll(requests.Select(patientId => chat
            ? SendAsync(owner, patientId, "como foi ontem?")
            : ReadPrescriptionAsync(owner, patientId)));

        Assert.Equal(5, responses.Count(response => response.StatusCode == HttpStatusCode.OK));
        Assert.All(
            responses.Where(response => response.StatusCode != HttpStatusCode.OK),
            response => Assert.Equal(HttpStatusCode.TooManyRequests, response.StatusCode));
    }

    private static bool Contains(string file, string marker)
    {
        try
        {
            using var stream = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            return new StreamReader(stream, Encoding.Latin1).ReadToEnd().Contains(marker);
        }
        catch (IOException)
        {
            // O arquivo de outro teste sumiu no meio.
            return false;
        }
    }
}
