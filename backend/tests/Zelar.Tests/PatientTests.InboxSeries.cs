using System.Text.Json.Nodes;

namespace Zelar.Tests;

/// <summary>O aviso de uma série de plantões.</summary>
public sealed partial class PatientTests
{
    [Theory]
    [InlineData("confirm_shift")]
    [InlineData("decline_shift")]
    public async Task Aviso_da_serie_responde_por_todos_os_plantoes(string action)
    {
        var team = await TeamAsync();
        var shifts = await SeriesAsync(team.Owner, team.PatientId, team.CaregiverId);
        var item = Assert.Single(await InboxAsync(team.Caregiver));

        await ActAsync(team.Caregiver, item, action);

        var left = (await GetScheduleAsync(team.Owner, team.PatientId, 2, 8))["shifts"]!.AsArray();
        Assert.Equal(action == "confirm_shift" ? shifts.Count(shift => Within(shift!, 8)) : 0, left.Count);
        Assert.All(left, shift => Assert.Equal("scheduled", Text(shift!, "status")));
        Assert.DoesNotContain(await InboxAsync(team.Caregiver), notice => notice["pending"]!.GetValue<bool>());

        static bool Within(JsonNode shift, int day) =>
            shift["start"]!.GetValue<DateTimeOffset>() < Local(day, 0);
    }

    [Theory]
    [InlineData("delete")]
    [InlineData("confirm")]
    public async Task Responder_um_dia_nao_tira_o_aviso_da_serie(string change)
    {
        var team = await TeamAsync();
        var first = (await SeriesAsync(team.Owner, team.PatientId, team.CaregiverId))[0]!;

        var response = change == "delete"
            ? await DeleteShiftAsync(team.Owner, team.PatientId, first)
            : await ConfirmAsync(team.Caregiver, team.PatientId, first);

        Assert.True(response.IsSuccessStatusCode);
        Assert.True(Assert.Single(await InboxAsync(team.Caregiver))["pending"]!.GetValue<bool>());
    }
}
