using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using Zelar.Api.Modules.Team;

namespace Zelar.Tests;

/// <summary>O cartão mostra tudo o que a confirmação grava ou desfaz.</summary>
public sealed partial class PatientTests
{
    [Fact]
    public async Task C8_3_Cartao_mostra_o_tipo_da_rotina()
    {
        var team = await TeamAsync();
        var routine = await AddItemAsync(team.Owner, team.PatientId, "routines", NewRoutine("bath"));

        var card = await ProposeAsync(
            team.Owner, team.PatientId, "propose_plan_change", RoutineInput(routine, new { routineType = "meal" }));

        Assert.Contains("Tipo: Banho", Text(card["change"]!, "before"));
        Assert.Contains("Tipo: Refeição", Text(card["change"]!, "after"));
    }

    [Fact]
    public async Task C8_3_Trocar_o_tipo_de_sinais_vitais_fica_para_a_tela()
    {
        var team = await TeamAsync();
        var routine = await AddItemAsync(team.Owner, team.PatientId, "routines", NewRoutine("vitals"));

        var run = await RunToolAsync(
            team.Owner, team.PatientId, "propose_plan_change", RoutineInput(routine, new { routineType = "meal" }));

        Assert.True(run.IsError, run.Result);
        Assert.Contains("limites", run.Result);
    }

    [Theory]
    [InlineData("2", "contado de 31/12")]
    [InlineData("3", "contado de 01/01")]
    public async Task C8_3_Dia_de_que_se_conta_so_muda_com_o_intervalo(string every, string expected)
    {
        var team = await TeamAsync();
        var medication = NewMedication();
        medication["days"] = JsonNode.Parse("""{"kind": "every_n_days", "every": 2, "from": "2029-12-31"}""");
        var item = await AddItemAsync(team.Owner, team.PatientId, "medications", medication);

        var card = await ProposeAsync(
            team.Owner, team.PatientId, "propose_plan_change",
            PlanInput("update", item["id"]!.GetValue<string>(), new { amount = "2", everyNDays = every }));

        Assert.Contains("contado de 31/12", Text(card["change"]!, "before"));
        Assert.Contains(expected, Text(card["change"]!, "after"));
    }

    [Theory]
    [InlineData("update")]
    [InlineData("suspend")]
    public async Task C2_3_Cartao_avisa_que_cancela_a_mudanca_agendada(string operation)
    {
        var team = await TeamAsync();
        var item = await AddItemAsync(team.Owner, team.PatientId, "medications", NewMedication());
        var scheduled = await ReadAsync(await PutItemAsync(
            team.Owner, team.PatientId, "medications", item, NewMedication(strength: "80 mg"),
            _clock.Now.AddDays(3)));

        var card = await ProposeAsync(
            team.Owner, team.PatientId, "propose_plan_change",
            PlanInput(operation, scheduled["id"]!.GetValue<string>(), new { amount = "2" }, "Pausa"));

        Assert.Contains("cancela a mudança agendada para 04/01 às 23:00", Text(card["change"]!, "after"));
    }

    [Fact]
    public async Task C8_P5_Reescrita_de_resposta_diz_a_duvida()
    {
        var team = await TeamAsync();
        var question = await AskAsync(team.Caregiver, team.PatientId);

        var card = await ProposeAsync(
            team.Owner, team.PatientId, "propose_message",
            MessageInput("answer", "pode sim ne", "Pode sim.", question["id"]!.GetValue<string>()));

        Assert.Equal("rewrite", Text(card, "kind"));
        Assert.Equal("Responder a dúvida", Text(card["change"]!, "title"));
        Assert.Equal(Text(question, "text"), Text(card["change"]!, "before"));
        Assert.DoesNotContain(Text(question, "text"), Text(card, "text"));
    }

    [Theory]
    [InlineData("roles")]
    [InlineData("remove")]
    public async Task C1_7_Cartao_avisa_dos_convites_que_caem(string operation)
    {
        var team = await TeamAsync();
        var (second, secondId) = await AddNewMemberAsync(team.PatientId, Role.Responsible);
        await InviteAsync(second, team.PatientId);

        var card = await ProposeAndConfirmAsync(
            team, "propose_access_change", AccessInput(operation, secondId.ToString(), ["family"]));

        Assert.Contains("convites que enviou são cancelados (Joana Silva)", Text(card["change"]!, "after"));
        Assert.Empty((await GetAsync(team.Owner, Route(team.PatientId, "invitations"))).AsArray());
        var action = Assert.Single(await ActionsAsync(team.Owner, team.PatientId));
        Assert.Contains(Text(card["change"]!, "title"), Text(action, "after"));
        await UsingDatabaseAsync(async database => Assert.Equal(
            (await database.Memberships.SingleAsync(member => member.UserId == secondId, Cancellation)).Id,
            action["entityId"]!.GetValue<Guid>()));
    }

    [Fact]
    public async Task C8_3_Rastro_da_escala_diz_quem()
    {
        var team = await TeamAsync();

        await ProposeAndConfirmAsync(
            team, "propose_schedule_change",
            ScheduleInput("assign", memberId: team.CaregiverId.ToString(), day: 3));

        var action = Assert.Single(await ActionsAsync(team.Owner, team.PatientId));
        Assert.StartsWith("Escalar Carla: ", Text(action, "after"));
    }

    [Fact]
    public async Task C5_4_Repeticao_que_pula_o_primeiro_dia_nao_vira_cartao()
    {
        var team = await TeamAsync();

        var run = await RunToolAsync(
            team.Owner, team.PatientId, "propose_schedule_change",
            ScheduleInput("assign", memberId: team.CaregiverId.ToString(), day: 3, repeat: "weekdays:1"));

        Assert.True(run.IsError, run.Result);
        Assert.Contains("primeiro dia", run.Result);
    }

    [Fact]
    public async Task C5_9_Aprovar_mostra_avisos_e_os_pedidos_recusados_junto()
    {
        var team = await TeamAsync();
        var (other, otherId) = await AddNewMemberAsync(team.PatientId, Role.Caregiver);
        await RenameAsync(otherId, "Joana Prado");
        await ScheduleAsync(team.Owner, team.PatientId, NewShift(team.CaregiverId, Local(4, 22), Local(5, 2)));
        var mine = await ReadAsync(
            await VolunteerAsync(team.Caregiver, team.PatientId, NewRequest(Local(5, 8), Local(5, 16))));
        await ReadAsync(await VolunteerAsync(other, team.PatientId, NewRequest(Local(5, 10), Local(5, 14))));

        var card = await ProposeAsync(
            team.Owner, team.PatientId, "propose_schedule_change",
            ScheduleInput("approve", mine["id"]!.GetValue<string>()));

        var after = Text(card["change"]!, "after");
        Assert.Contains("menos de 11 h de descanso", after);
        Assert.Contains("recusa o pedido de Joana", after);
    }

    [Theory]
    [InlineData("confirm", "confirmada")]
    [InlineData("cancel", "cancelada")]
    [InlineData("nothing", "pendente")]
    public async Task C8_3_Modelo_fica_sabendo_o_desfecho_da_proposta(string answer, string outcome)
    {
        var team = await TeamAsync();
        var card = await ProposeRemedyAsync(team.Owner, team.PatientId);
        if (answer == "confirm")
        {
            await ReadAsync(await ConfirmProposalAsync(team.Owner, team.PatientId, card));
        }
        else if (answer == "cancel")
        {
            await ReadAsync(await CancelProposalAsync(team.Owner, team.PatientId, card));
        }

        await ReadAsync(await SendAsync(team.Owner, team.PatientId, "E então?"));

        var context = Text(_model.Requests[^1]["messages"]!.AsArray()[^1]!, "content");
        Assert.Contains($"\"ferramenta\":\"propose_plan_change\",\"desfecho\":\"{outcome}\"", context);
    }

    [Fact]
    public async Task C8_3_Um_cartao_vale_tambem_para_sem_permissao()
    {
        var team = await TeamAsync();
        _model.Call("record_care", CareInput("hygiene"));
        _model.Call("propose_plan_change", PlanInput("create", fields: NewRemedyFields()));
        _model.Say("Gravei.");

        var reply = await ReadAsync(await SendAsync(team.Caregiver, team.PatientId, Ask));

        Assert.Single(reply["saved"]!.AsArray());
        Assert.Null(reply["kind"]);
    }

    [Fact]
    public async Task C1_4_Envio_e_saida_usam_o_relogio_de_depois_da_trava()
    {
        var team = await TeamAsync();

        var responses = await HoldLockAsync(
            team.PatientId,
            _ =>
            {
                _clock.Now = _clock.Now.AddMinutes(1);
                return Task.CompletedTask;
            },
            () => team.Owner.PostAsJsonAsync(
                Route(team.PatientId, "invitations"), NewInvitation(), Cancellation),
            () => team.Owner.DeleteAsync(Route(team.PatientId, $"members/{team.CaregiverId}"), Cancellation));

        Assert.All(responses, response => Assert.True(response.IsSuccessStatusCode));
        await UsingDatabaseAsync(async database =>
        {
            Assert.Equal(_clock.Now, (await database.Invitations.SingleAsync(Cancellation)).SentAt);
            Assert.Equal(
                _clock.Now,
                (await database.Memberships.SingleAsync(
                    member => member.UserId == team.CaregiverId, Cancellation)).LastRemovedAt);
        });
    }

    private static object RoutineInput(JsonNode item, object fields) => new
    {
        operation = "update",
        planItemId = item["id"]!.GetValue<string>(),
        kind = "routine",
        fields,
        reason = "",
        effectiveFrom = "",
    };
}
