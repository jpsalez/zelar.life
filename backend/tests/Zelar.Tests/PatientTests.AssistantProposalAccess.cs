using System.Net;
using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;

namespace Zelar.Tests;

/// <summary>Propostas de acesso, recado e "Jeito dela".</summary>
public sealed partial class PatientTests
{
    [Fact]
    public async Task C1_4_Convite_so_sai_na_confirmacao_com_o_codigo_uma_vez()
    {
        var team = await TeamAsync();
        var before = await DomainStateAsync();

        var card = await ProposeAsync(team.Owner, team.PatientId, "propose_access_change", AccessInput("invite"));
        Assert.Contains("11977778899", Text(card["change"]!, "title"));
        Assert.Equal(before, await DomainStateAsync());
        var confirmed = await ReadAsync(await ConfirmProposalAsync(team.Owner, team.PatientId, card));
        var again = await ReadAsync(await ConfirmProposalAsync(team.Owner, team.PatientId, card));

        Assert.NotEmpty(Text(confirmed, "invitationCode"));
        Assert.Null(again["invitationCode"]);
        var invitations = (await GetAsync(team.Owner, Route(team.PatientId, "invitations"))).AsArray();
        var id = Assert.Single(invitations)!["id"]!.GetValue<string>();
        var action = Assert.Single(await ActionsAsync(team.Owner, team.PatientId));
        Assert.DoesNotContain("977778899", action.ToJsonString());

        await ProposeAndConfirmAsync(team, "propose_access_change", AccessInput("cancel", id));
        Assert.Empty((await GetAsync(team.Owner, Route(team.PatientId, "invitations"))).AsArray());
    }

    [Fact]
    public async Task Convite_por_email_pelo_cartao_so_sai_depois_da_confirmacao()
    {
        var team = await TeamAsync();
        var card = await ProposeAsync(
            team.Owner, team.PatientId, "propose_access_change", AccessInput("invite", contact: "joana@exemplo.com"));
        await SendQueuedEmailsAsync();
        Assert.DoesNotContain(_emails.Messages, message => message.To == "joana@exemplo.com");

        var confirmed = await ReadAsync(await ConfirmProposalAsync(team.Owner, team.PatientId, card));
        await ReadAsync(await ConfirmProposalAsync(team.Owner, team.PatientId, card));
        await SendQueuedEmailsAsync();

        Assert.True(confirmed["invitationEmailed"]!.GetValue<bool>());
        var sent = Assert.Single(_emails.Messages, message => message.To == "joana@exemplo.com");
        Assert.Contains($"/convite/{Text(confirmed, "invitationCode")}", sent.Body);
    }

    [Theory]
    [InlineData("roles")]
    [InlineData("remove")]
    public async Task C1_7_Papeis_e_remocao_pelo_cartao(string operation)
    {
        var team = await TeamAsync();

        var card = await ProposeAndConfirmAsync(
            team, "propose_access_change",
            AccessInput(operation, team.CaregiverId.ToString(), roles: ["family"]));

        // Mudar de papel não tira ninguém da escala: só sair.
        var removed = operation == "remove";
        Assert.Equal(removed, Text(card["change"]!, "after").Contains("turnos futuros"));
        var response = await team.Caregiver.GetAsync(Route(team.PatientId, "caregivers"), Cancellation);
        Assert.Equal(removed ? HttpStatusCode.NotFound : HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task C1_3_So_o_responsavel_propoe_acessos_e_plano()
    {
        var team = await TeamAsync();
        var before = await DomainStateAsync();

        var access = await ProposeAsync(
            team.Caregiver, team.PatientId, "propose_access_change", AccessInput("invite"));
        var plan = await ProposeRemedyAsync(team.Family, team.PatientId);

        Assert.Equal("no-permission", Text(access, "kind"));
        Assert.Equal("no-permission", Text(plan, "kind"));
        Assert.Equal(before, await DomainStateAsync());
    }

    [Fact]
    public async Task C8_P5_Texto_reescrito_so_vai_com_o_aceite()
    {
        var team = await TeamAsync();
        var before = await DomainStateAsync();

        var card = await ProposeAsync(
            team.Caregiver, team.PatientId, "propose_message",
            MessageInput("question", "a fralda ta acabando ne", "A fralda está acabando."));
        Assert.Equal("rewrite", Text(card, "kind"));
        Assert.Equal("a fralda ta acabando ne", Text(card, "original"));
        Assert.Equal(before, await DomainStateAsync());

        var sent = await ReadAsync(await ConfirmProposalAsync(team.Caregiver, team.PatientId, card));

        Assert.Equal("sent", Text(sent, "resolved"));
        Assert.Equal(["question"], await NoticeKindsAsync(team.Owner));
        await UsingDatabaseAsync(async database =>
        {
            Assert.Equal("A fralda está acabando.", (await database.Questions.SingleAsync(Cancellation)).Text);
            var action = await database.AgentActions.SingleAsync(Cancellation);
            Assert.Null(action.Before);
            Assert.Null(action.After);
        });
    }

    [Fact]
    public async Task C2_2_Resposta_a_duvida_pelo_cartao_e_so_uma_vez()
    {
        var team = await TeamAsync();
        await AskAsync(team.Caregiver, team.PatientId);
        var pending = await RunToolAsync(team.Owner, team.PatientId, "get_pending_items", "{}");
        var questionId = pending.Json["items"]!.AsArray()
            .Select(item => item!["questionId"]?.GetValue<string>()).Single(id => id is not null)!;
        var input = MessageInput("answer", "Pode sim.", "Pode sim.", questionId);
        var card = await ProposeAsync(team.Owner, team.PatientId, "propose_message", input);
        var late = await ProposeAsync(team.Owner, team.PatientId, "propose_message", input);

        await ReadAsync(await ConfirmProposalAsync(team.Owner, team.PatientId, card));

        await AssertErrorAsync(
            await ConfirmProposalAsync(team.Owner, team.PatientId, late), HttpStatusCode.Conflict, "conflict");
        Assert.Contains("question_answered", await NoticeKindsAsync(team.Caregiver));
    }

    private static object AccessInput(
        string operation, string id = "", string[]? roles = null, string contact = "(11) 97777-8899") => new
        {
            operation,
            memberOrInviteId = id,
            name = "Joana Silva",
            relation = "Cuidadora",
            contact,
            roles = roles ?? ["caregiver"],
        };

    private static object MessageInput(string kind, string original, string rewritten, string questionId = "") =>
        new { kind, questionId, original, rewritten };
}
