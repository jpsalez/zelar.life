using System.Net;
using System.Text.Json.Nodes;
using Zelar.Api.Modules.Team;

namespace Zelar.Tests;

/// <summary>Telas velhas e desfazer fora de hora: a Caixa não pode agir sobre o que já mudou.</summary>
public sealed partial class PatientTests
{
    [Fact]
    public async Task Item_resolvido_por_outro_caminho_nao_executa_a_acao()
    {
        var team = await TeamAsync();
        var shift = await ScheduleAsync(
            team.Owner, team.PatientId, NewShift(team.CaregiverId, Local(3, 8), Local(3, 16)));
        var item = Assert.Single(await InboxAsync(team.Caregiver));
        await ReadAsync(await ConfirmAsync(team.Caregiver, team.PatientId, shift));

        await AssertErrorAsync(
            await PostActionAsync(team.Caregiver, item, "decline_shift"),
            HttpStatusCode.Conflict, "action_not_available");

        Assert.Single((await GetScheduleAsync(team.Owner, team.PatientId, 3, 4))["shifts"]!.AsArray());
    }

    [Theory]
    [InlineData("confirm_shift", false)]
    [InlineData("confirm_shift", true)]
    [InlineData("decline_shift", false)]
    [InlineData("decline_shift", true)]
    public async Task Reenvio_da_acao_no_plantao_devolve_o_mesmo_item(string action, bool series)
    {
        var team = await TeamAsync();
        if (series)
        {
            await SeriesAsync(team.Owner, team.PatientId, team.CaregiverId);
        }
        else
        {
            await ScheduleAsync(team.Owner, team.PatientId, NewShift(team.CaregiverId, Local(3, 8), Local(3, 16)));
        }

        var item = Assert.Single(await InboxAsync(team.Caregiver));
        var first = await ActAsync(team.Caregiver, item, action);

        var again = await ActAsync(team.Caregiver, item, action);

        Assert.Equal(Text(first, "outcome"), Text(again, "outcome"));
    }

    [Fact]
    public async Task Quem_chega_depois_nao_ganha_o_desfecho()
    {
        var team = await TeamAsync();
        var (responsible, _) = await AddNewMemberAsync(team.PatientId, Role.Responsible);
        await ReadAsync(await VolunteerAsync(team.Caregiver, team.PatientId, NewRequest(Local(5, 8), Local(5, 16))));
        var mine = Assert.Single(await InboxAsync(team.Owner));
        var theirs = Assert.Single(await InboxAsync(responsible));
        await ActAsync(team.Owner, mine, "approve");

        await AssertErrorAsync(
            await PostActionAsync(responsible, theirs, "approve"),
            HttpStatusCode.Conflict, "action_not_available");

        Assert.Empty(await InboxAsync(responsible));
        Assert.StartsWith("Você aprovou", Text(Assert.Single(await InboxAsync(team.Owner)), "outcome"));
    }

    [Theory]
    [InlineData("remove")]
    [InlineData("edit")]
    [InlineData("decline")]
    public async Task Desfazer_aprovacao_de_turno_que_ja_mudou_e_recusado(string change)
    {
        var team = await TeamAsync();
        var item = await ApprovedVolunteerAsync(team, "approve");
        var shift = (await GetScheduleAsync(team.Owner, team.PatientId, 5, 6))["shifts"]!.AsArray()[0]!;
        var edited = NewShift(team.CaregiverId, Local(5, 9), Local(5, 16));
        edited["version"] = shift["version"]!.DeepClone();
        var response = change switch
        {
            "remove" => await team.Owner.DeleteAsync(
                Route(team.PatientId, $"members/{team.CaregiverId}"), Cancellation),
            "edit" => await PutShiftAsync(team.Owner, team.PatientId, shift, edited),
            _ => await DeclineAsync(team.Caregiver, team.PatientId, shift),
        };
        Assert.True(response.IsSuccessStatusCode);

        await AssertErrorAsync(await UndoActionAsync(team.Owner, item), HttpStatusCode.Conflict, "undo_expired");
    }

    [Theory]
    [InlineData("filled", "not_vacant")]
    [InlineData("removed", "not_a_caregiver")]
    public async Task Desfazer_recusa_exige_que_o_pedido_ainda_caiba(string change, string code)
    {
        var team = await TeamAsync();
        var item = await ApprovedVolunteerAsync(team, "reject");
        if (change == "filled")
        {
            var (_, otherId) = await AddNewMemberAsync(team.PatientId, Role.Caregiver);
            await ScheduleAsync(team.Owner, team.PatientId, NewShift(otherId, Local(5, 8), Local(5, 16)));
        }
        else
        {
            await ReadAsync(await team.Owner.DeleteAsync(
                Route(team.PatientId, $"members/{team.CaregiverId}"), Cancellation));
        }

        await AssertErrorAsync(await UndoActionAsync(team.Owner, item), HttpStatusCode.Conflict, code);
    }

    /// <returns>O item do responsável, já respondido.</returns>
    private async Task<JsonNode> ApprovedVolunteerAsync(Team team, string answer)
    {
        await ReadAsync(await VolunteerAsync(team.Caregiver, team.PatientId, NewRequest(Local(5, 8), Local(5, 16))));
        return await ActAsync(team.Owner, Assert.Single(await InboxAsync(team.Owner)), answer);
    }
}
