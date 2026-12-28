using System.Net;
using System.Net.Http.Json;
using Anthropic.Exceptions;
using Microsoft.EntityFrameworkCore;

namespace Zelar.Tests;

/// <summary>O resumo da passagem sugerido por IA.</summary>
public sealed partial class PatientTests
{
    [Fact]
    public async Task C8_1_Resumo_por_IA_e_uma_chamada_isolada_e_nao_grava_nada()
    {
        var care = await CareWithIncidentAsync();
        _model.Say("Teve uma queda leve às 23:00.");

        var reply = await ReadAsync(await SummarizeAsync(care.Caregiver, care.PatientId));

        Assert.Equal("Teve uma queda leve às 23:00.", Text(reply, "summary"));
        var request = Assert.Single(_model.Requests);
        Assert.Equal("claude-haiku-5-5", Text(request, "model"));
        Assert.Null(request["tools"]);
        Assert.Null(request["cache_control"]);
        var message = Assert.Single(request["messages"]!.AsArray())!;
        Assert.StartsWith("""{"resumo":"23:00 Ocorrência: queda (leve). Queda""", Text(message, "content"));
        await UsingDatabaseAsync(async database =>
        {
            Assert.Empty(await database.Handoffs.ToListAsync(Cancellation));
            Assert.Empty(await database.AssistantMessages.ToListAsync(Cancellation));
        });
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task C8_P5_Resumo_so_vale_com_aceite(bool accepted)
    {
        var care = await CareWithIncidentAsync();
        _model.Say("Texto da IA.");
        var suggestion = Text(await ReadAsync(await SummarizeAsync(care.Caregiver, care.PatientId)), "summary");
        var end = NewEnd(note: null);
        if (accepted)
        {
            end["handoff"]!["summary"] = suggestion;
        }

        var handoff = (await ReadAsync(await EndAsync(care, end)))["handoff"]!;

        var seenByOwner = await GetAsync(care.Owner, Route(care.PatientId, $"handoffs/{Id(handoff)}"));
        var original = Text(seenByOwner, "originalSummary");
        Assert.Contains("Ocorrência: queda", original);
        Assert.Equal(accepted ? "Texto da IA." : original, Text(seenByOwner, "summary"));
    }

    [Theory]
    [InlineData("failure")]
    [InlineData("refusal")]
    [InlineData("max_tokens")]
    public async Task C8_8_Falha_no_resumo_por_IA_deixa_o_resumo_por_regra(string failure)
    {
        var care = await CareWithIncidentAsync();
        if (failure == "failure")
        {
            _model.Fail(new AnthropicIOException("sem rede", new HttpRequestException()));
        }
        else
        {
            _model.Stop(failure, FakeAssistantModel.Text("cortado"));
        }

        var response = await SummarizeAsync(care.Caregiver, care.PatientId);

        await AssertErrorAsync(response, HttpStatusCode.ServiceUnavailable, "ai_unavailable");
        var draft = await GetAsync(care.Caregiver, Route(care.PatientId, "handoffs/draft"));
        Assert.Contains("Ocorrência: queda", Text(draft, "summary"));
    }

    [Fact]
    public async Task C1_6_Resumo_por_IA_exige_turno_consentimento_e_vinculo()
    {
        var care = await CareWithIncidentAsync();
        var (outsider, _) = await SignUpAsync();

        await AssertErrorAsync(
            await SummarizeAsync(care.Owner, care.PatientId), HttpStatusCode.Conflict, "shift_not_active");
        await AssertErrorAsync(
            await SummarizeAsync(outsider, care.PatientId), HttpStatusCode.NotFound, "not_found");
        await ReadAsync(await care.Owner.PatchAsJsonAsync(
            Route(care.PatientId, "consent"), new { aiProcessing = false, photos = false }, Cancellation));
        await AssertErrorAsync(
            await SummarizeAsync(care.Caregiver, care.PatientId),
            HttpStatusCode.Conflict, "ai_consent_required");

        Assert.Empty(_model.Requests);
    }

    [Fact]
    public async Task Sem_registros_no_turno_o_modelo_nao_e_chamado()
    {
        var care = await CareAsync();

        var reply = await ReadAsync(await SummarizeAsync(care.Caregiver, care.PatientId));

        Assert.Equal("", Text(reply, "summary"));
        Assert.Empty(_model.Requests);
    }

    [Fact]
    public async Task Resumo_por_IA_aceita_5_a_cada_10_minutos_por_pessoa()
    {
        var care = await CareWithIncidentAsync();
        for (var call = 0; call < 5; call++)
        {
            await ReadAsync(await SummarizeAsync(care.Caregiver, care.PatientId));
        }

        await AssertErrorAsync(
            await SummarizeAsync(care.Caregiver, care.PatientId), HttpStatusCode.TooManyRequests, "rate_limited");
        Assert.Equal(5, _model.Requests.Count);
        _clock.Now = _clock.Now.AddMinutes(10);
        await ReadAsync(await SummarizeAsync(care.Caregiver, care.PatientId));
    }

    private async Task<Care> CareWithIncidentAsync()
    {
        var care = await CareAsync();
        await ReadAsync(await PostRecordAsync(care.Caregiver, care.PatientId, NewRecord("incident")));
        return care;
    }

    private static Task<HttpResponseMessage> SummarizeAsync(HttpClient client, Guid patientId) =>
        client.PostAsync(Route(patientId, "handoffs/draft/ai-summary"), null, Cancellation);
}
