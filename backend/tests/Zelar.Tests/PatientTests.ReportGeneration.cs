using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Zelar.Api.Modules.Team;

namespace Zelar.Tests;

/// <summary>O que pode mudar enquanto o modelo escreve, o reenvio e o limite.</summary>
public sealed partial class PatientTests
{
    [Fact]
    public async Task Reenvio_nao_chama_o_modelo_de_novo()
    {
        var (team, _) = await ReportTeamAsync();
        var request = AiRequest(Guid.CreateVersion7());
        var held = _model.Hold();

        var first = PostReportAsync(team.Owner, team.PatientId, request);
        await UntilAsync(() => _model.Requests.Count == 1);
        await AssertErrorAsync(
            await PostReportAsync(team.Owner, team.PatientId, request), HttpStatusCode.Conflict, "in_progress");
        held.SetResult(FakeAssistantModel.Response(
            "end_turn", FakeAssistantModel.Text(Narrative("mood", Sentence("Humor habitual.", "f1")))));
        var report = await ReadAsync(await first);
        var again = await ReadAsync(await PostReportAsync(team.Owner, team.PatientId, request));

        Assert.Equal(report.ToJsonString(), again.ToJsonString());
        Assert.Single(_model.Requests);
        Assert.Equal(1, await CountReportsAsync(team.PatientId));
    }

    [Theory]
    [InlineData("saiu", HttpStatusCode.NotFound, "not_found")]
    [InlineData("virou cuidador", HttpStatusCode.Forbidden, "forbidden")]
    [InlineData("deixou de ser responsável", HttpStatusCode.Conflict, "conflict")]
    public async Task C9_2_Acesso_mudado_durante_a_chamada_nao_grava(
        string change, HttpStatusCode status, string code)
    {
        var (team, _) = await ReportTeamAsync();
        var held = _model.Hold();
        var pending = PostReportAsync(team.Owner, team.PatientId, AiRequest());
        await UntilAsync(() => _model.Requests.Count == 1);

        if (change == "saiu")
        {
            await UsingDatabaseAsync(database => database.Memberships
                .Where(membership => membership.UserId == team.OwnerId)
                .ExecuteUpdateAsync(set => set.SetProperty(entity => entity.RemovedAt, _clock.Now), Cancellation));
        }
        else
        {
            var role = change == "virou cuidador" ? Role.Caregiver : Role.Family;
            await SetRolesAsync(team.PatientId, team.OwnerId, role);
        }

        held.SetResult(FakeAssistantModel.Response(
            "end_turn", FakeAssistantModel.Text(Narrative("mood", Sentence("Humor habitual.", "f1")))));

        await AssertErrorAsync(await pending, status, code);
        Assert.Equal(0, await CountReportsAsync(team.PatientId));
    }

    [Fact]
    public async Task C1_6_Consentimento_retirado_durante_a_chamada_descarta_o_texto()
    {
        var (team, _) = await ReportTeamAsync();
        var held = _model.Hold();
        var pending = PostReportAsync(team.Owner, team.PatientId, AiRequest());
        await UntilAsync(() => _model.Requests.Count == 1);

        await ReadAsync(await team.Owner.PatchAsJsonAsync(
            Route(team.PatientId, "consent"), new { aiProcessing = false, photos = false }, Cancellation));
        held.SetResult(FakeAssistantModel.Response(
            "end_turn", FakeAssistantModel.Text(Narrative("mood", Sentence("Humor habitual.", "f1")))));
        var report = await ReadAsync(await pending);

        Assert.True(report["withoutAi"]!.GetValue<bool>());
        Assert.Empty(SentenceTexts(report, "mood"));
        Assert.Null((await StoredAsync(report)).AiDraft);
    }

    [Fact]
    public async Task Relatorio_com_IA_conta_no_limite_diario()
    {
        var (team, _) = await ReportTeamAsync();
        for (var attempt = 0; attempt < 5; attempt++)
        {
            _model.Say(Narrative("mood"));
            await ReadAsync(await PostReportAsync(team.Owner, team.PatientId, AiRequest()));
        }

        await AssertErrorAsync(
            await PostReportAsync(team.Owner, team.PatientId, AiRequest()),
            HttpStatusCode.TooManyRequests, "rate_limited");

        Assert.Equal(5, _model.Requests.Count);
        await ReadAsync(await PostReportAsync(team.Owner, team.PatientId, ReportRequest("family")));
    }
}
