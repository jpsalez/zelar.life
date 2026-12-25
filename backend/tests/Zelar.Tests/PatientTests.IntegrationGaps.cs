using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using Zelar.Api.Modules.Team;

namespace Zelar.Tests;

/// <summary>O que a integração das telas pediu a mais: convite, lista de relatórios, limite e "já cuidou".</summary>
public sealed partial class PatientTests
{
    [Fact]
    public async Task Convite_recusado_se_distingue_do_cancelado()
    {
        var (owner, _) = await SignUpAsync();
        var patientId = await CreatePatientAsync(owner);
        var declined = await InviteAsync(owner, patientId);
        var canceled = await InviteAsync(owner, patientId, "outra@exemplo.com");
        var (guest, _) = await SignUpAsync();
        await guest.PostAsJsonAsync($"{InviteRoute(declined)}/decline", new { }, Cancellation);
        await owner.DeleteAsync(Route(patientId, $"invitations/{canceled["id"]}"), Cancellation);

        Assert.Equal("declined", Text(await GetAsync(guest, InviteRoute(declined)), "status"));
        Assert.Equal("canceled", Text(await GetAsync(guest, InviteRoute(canceled)), "status"));
    }

    [Fact]
    public async Task Convite_diz_so_a_quem_esta_logado_se_a_conta_ja_faz_parte_do_cuidado()
    {
        var team = await TeamAsync();
        var invitation = await InviteAsync(team.Owner, team.PatientId);
        var (outsider, _) = await SignUpAsync();
        var (removed, removedId) = await SignUpAsync();
        await AddMemberAsync(removedId, team.PatientId, Role.Family, removedAt: _clock.Now);
        using var anonymous = _api.CreateClient();

        Assert.True((await GetAsync(team.Caregiver, InviteRoute(invitation)))["alreadyMember"]!.GetValue<bool>());
        Assert.False((await GetAsync(outsider, InviteRoute(invitation)))["alreadyMember"]!.GetValue<bool>());
        Assert.False((await GetAsync(removed, InviteRoute(invitation)))["alreadyMember"]!.GetValue<bool>());
        Assert.Null((await GetAsync(anonymous, InviteRoute(invitation)))["alreadyMember"]);
    }

    [Fact]
    public async Task Lista_de_relatorios_traz_a_conferencia_e_so_o_link_ativo()
    {
        var (team, _) = await ReportTeamAsync();
        var draft = await GenerateAsync(team.Owner, team.PatientId, "family");
        var (linked, _) = await LinkedAsync(team.Owner, team.PatientId);
        var route = Route(team.PatientId, "reports");

        var listed = (await GetAsync(team.Owner, route)).AsArray();
        await ReadAsync(await team.Owner.DeleteAsync(ReportRoute(linked, "/link"), Cancellation));
        var revoked = (await GetAsync(team.Owner, route)).AsArray();
        await ReadAsync(await PostLinkAsync(team.Owner, linked));
        await LaterAsync(TimeSpan.FromDays(8), [team.Owner]);
        var expired = (await GetAsync(team.Owner, route)).AsArray();

        var withLink = listed.Single(item => Id(item!) == Id(linked))!;
        Assert.Equal(Instant(linked, "reviewedAt"), Instant(withLink, "reviewedAt"));
        Assert.Equal(Instant(linked["link"]!, "expiresAt"), Instant(withLink, "linkExpiresAt"));
        var unreviewed = listed.Single(item => Id(item!) == Id(draft))!;
        Assert.Null(unreviewed["reviewedAt"]);
        Assert.Null(unreviewed["linkExpiresAt"]);
        foreach (var list in new[] { revoked, expired })
        {
            var item = list.Single(item => Id(item!) == Id(linked))!;
            Assert.NotNull(item["reviewedAt"]);
            Assert.Null(item["linkExpiresAt"]);
        }
    }

    [Fact]
    public async Task Esperar_a_geracao_e_reenviar_o_relatorio_gravado_nao_gastam_o_limite()
    {
        var (team, _) = await ReportTeamAsync();
        var request = AiRequest(Guid.CreateVersion7());
        var held = _model.Hold();
        var first = PostReportAsync(team.Owner, team.PatientId, request);
        await UntilAsync(() => _model.Requests.Count == 1);

        for (var attempt = 0; attempt < 25; attempt++)
        {
            await AssertErrorAsync(
                await PostReportAsync(team.Owner, team.PatientId, request), HttpStatusCode.Conflict, "in_progress");
        }

        held.SetResult(FakeAssistantModel.Response(
            "end_turn", FakeAssistantModel.Text(Narrative("mood", Sentence("Humor habitual.", "f1")))));
        await ReadAsync(await first);
        for (var attempt = 0; attempt < 25; attempt++)
        {
            await ReadAsync(await PostReportAsync(team.Owner, team.PatientId, request));
        }

        // O limite é de 20 em 10 minutos: sobram 19.
        for (var attempt = 0; attempt < 19; attempt++)
        {
            await GenerateAsync(team.Owner, team.PatientId, "family");
        }

        await AssertErrorAsync(
            await PostReportAsync(team.Owner, team.PatientId, ReportRequest("family")),
            HttpStatusCode.TooManyRequests, "rate_limited");
    }

    [Fact]
    public async Task Paciente_diz_se_quem_consulta_ja_fez_turno_com_ele()
    {
        var team = await TeamAsync();
        var otherPatientId = await CreatePatientAsync(team.Owner);
        await AddMemberAsync(team.CaregiverId, otherPatientId, Role.Family);
        await ReadAsync(await StartShiftAsync(team.Caregiver, team.PatientId, NewStart()));

        var patients = (await GetAsync(team.Caregiver, "/api/v1/patients")).AsArray();

        Assert.True(patients.Single(item => Id(item!) == team.PatientId)!["hadShift"]!.GetValue<bool>());
        Assert.False(patients.Single(item => Id(item!) == otherPatientId)!["hadShift"]!.GetValue<bool>());
        Assert.False(Assert.Single((await GetAsync(team.Family, "/api/v1/patients")).AsArray())!["hadShift"]!
            .GetValue<bool>());
    }

    [Fact]
    public async Task Link_sem_consentimento_e_recusado_com_mensagem_propria()
    {
        var (team, _) = await ReportTeamAsync();
        var report = await ReviewAsync(team.Owner, await GenerateAsync(team.Owner, team.PatientId, "family"));
        await team.Owner.PostAsync($"{Route(team.PatientId, "consent")}/revoke", null, Cancellation);

        var problem = await AssertErrorAsync(
            await PostLinkAsync(team.Owner, report), HttpStatusCode.Conflict, "consent_required");

        Assert.Equal(
            "Sem consentimento ativo, o relatório não pode ser compartilhado por link.",
            problem.GetProperty("detail").GetString());
    }
}
