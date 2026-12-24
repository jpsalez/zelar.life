using System.Net;
using System.Text.Json.Nodes;

namespace Zelar.Tests;

/// <summary>Propostas de escala: a regra é a das telas, e só a confirmação grava.</summary>
public sealed partial class PatientTests
{
    [Fact]
    public async Task C8_3_Escalar_e_tirar_turno_pelo_cartao()
    {
        var team = await TeamAsync();

        var card = await ProposeAndConfirmAsync(
            team, "propose_schedule_change",
            ScheduleInput("assign", memberId: team.CaregiverId.ToString(), day: 3, repeat: "daily"));

        Assert.Equal("Escalar Carla", Text(card["change"]!, "title"));
        Assert.Contains("repete todos os dias", Text(card["change"]!, "after"));
        var shift = (await GetScheduleAsync(team.Owner, team.PatientId, 3, 4))["shifts"]!.AsArray()[0]!;

        await ProposeAndConfirmAsync(
            team, "propose_schedule_change",
            ScheduleInput("cancel", shift["id"]!.GetValue<string>(), scope: "following"));

        Assert.Empty((await GetScheduleAsync(team.Owner, team.PatientId, 3, 4))["shifts"]!.AsArray());
    }

    [Theory]
    [InlineData("confirm")]
    [InlineData("decline")]
    public async Task C5_3_Cuidador_responde_pelo_proprio_turno(string operation)
    {
        var team = await TeamAsync();
        var shift = await ScheduleAsync(
            team.Owner, team.PatientId, NewShift(team.CaregiverId, Local(3, 8), Local(3, 16)));
        var input = ScheduleInput(operation, shift["id"]!.GetValue<string>());

        var other = await ProposeAsync(team.Owner, team.PatientId, "propose_schedule_change", input);
        var card = await ProposeAsync(team.Caregiver, team.PatientId, "propose_schedule_change", input);
        var before = await DomainStateAsync();
        await ReadAsync(await ConfirmProposalAsync(team.Caregiver, team.PatientId, card));

        Assert.Equal("no-permission", Text(other, "kind"));
        Assert.Equal("confirm", Text(card, "kind"));
        Assert.NotEqual(before, await DomainStateAsync());
    }

    [Fact]
    public async Task C5_4_Turno_alterado_depois_da_proposta_nao_grava()
    {
        var team = await TeamAsync();
        var shift = await ScheduleAsync(
            team.Owner, team.PatientId, NewShift(team.CaregiverId, Local(3, 8), Local(3, 16)));
        var card = await ProposeAsync(
            team.Caregiver, team.PatientId, "propose_schedule_change",
            ScheduleInput("confirm", shift["id"]!.GetValue<string>()));
        var deleted = await team.Owner.DeleteAsync(Route(team.PatientId, $"shifts/{Id(shift)}"), Cancellation);
        Assert.True(deleted.IsSuccessStatusCode);
        var before = await DomainStateAsync();

        await AssertErrorAsync(
            await ConfirmProposalAsync(team.Caregiver, team.PatientId, card), HttpStatusCode.Conflict, "conflict");

        Assert.Equal(before, await DomainStateAsync());
    }

    [Fact]
    public async Task C5_6_Prontificar_e_aprovar_so_com_as_confirmacoes()
    {
        var team = await TeamAsync();
        var card = await ProposeAsync(
            team.Caregiver, team.PatientId, "propose_schedule_change", ScheduleInput("volunteer", day: 5));
        Assert.Empty(await NoticeKindsAsync(team.Owner));

        await ReadAsync(await ConfirmProposalAsync(team.Caregiver, team.PatientId, card));
        Assert.Equal(["volunteer_requested"], await NoticeKindsAsync(team.Owner));
        var seen = await RunToolAsync(
            team.Owner, team.PatientId, "get_schedule", """{"from":"2030-01-05","to":"2030-01-05"}""");
        var request = Assert.Single(seen.Json["requests"]!.AsArray())!;

        await ProposeAndConfirmAsync(
            team, "propose_schedule_change", ScheduleInput("approve", request["id"]!.GetValue<string>()));

        Assert.Single((await GetScheduleAsync(team.Owner, team.PatientId, 5, 6))["shifts"]!.AsArray());
    }

    [Fact]
    public async Task C5_2_Escala_so_o_responsavel_muda()
    {
        var team = await TeamAsync();
        var input = ScheduleInput("assign", memberId: team.CaregiverId.ToString(), day: 3);
        var before = await DomainStateAsync();

        var card = await ProposeAsync(team.Caregiver, team.PatientId, "propose_schedule_change", input);

        Assert.Equal("no-permission", Text(card, "kind"));
        Assert.Equal(before, await DomainStateAsync());
    }

    private static object ScheduleInput(
        string operation, string shiftId = "", string memberId = "", int day = 0, string repeat = "",
        string scope = "this") => new
        {
            operation,
            shiftId,
            memberId,
            start = day == 0 ? "" : $"2030-01-{day:00} 08:00",
            end = day == 0 ? "" : $"2030-01-{day:00} 16:00",
            repeat,
            until = "",
            scope,
        };
}
