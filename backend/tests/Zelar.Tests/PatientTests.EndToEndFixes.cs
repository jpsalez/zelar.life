using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using Zelar.Api.Modules.Team;

namespace Zelar.Tests;

/// <summary>Defeitos achados no teste de ponta a ponta. O relógio começa em 1/1/2030 às 23:00.</summary>
public sealed partial class PatientTests
{
    [Fact]
    public async Task Registro_no_minuto_do_inicio_do_turno_conta_uma_vez_so()
    {
        var team = await TeamAsync();
        var (next, _) = await AddNewMemberAsync(team.PatientId, Role.Caregiver);
        var minute = _clock.Now;
        _clock.Now += TimeSpan.FromSeconds(23);
        var shift = await ReadAsync(await StartShiftAsync(team.Caregiver, team.PatientId, NewStart()));

        var record = await ReadAsync(await PostRecordAsync(
            team.Caregiver, team.PatientId, NewRecord("incident", at: minute)));
        _clock.Now += TimeSpan.FromSeconds(10);
        var ended = await ReadAsync(await EndShiftAsync(team.Caregiver, team.PatientId, shift, NewEnd()));
        _clock.Now += TimeSpan.FromSeconds(10);
        await ReadAsync(await StartShiftAsync(next, team.PatientId, NewStart()));
        var draft = await GetAsync(next, Route(team.PatientId, "handoffs/draft"));

        Assert.False(record["offShift"]!.GetValue<bool>());
        Assert.Contains("Queda", Text(ended["handoff"]!, "summary"));
        Assert.DoesNotContain("Queda", Text(draft, "summary"));
    }

    [Fact]
    public async Task Cuidados_do_plano_sao_cadastrados_pelo_responsavel()
    {
        var team = await TeamAsync();
        var route = Route(team.PatientId, "plan/care-notes");
        var draft = new { kind = "restriction", title = "Sem sal", text = "Comida sem sal.", id = Guid.CreateVersion7() };

        var created = await ReadAsync(await team.Owner.PostAsJsonAsync(route, draft, Cancellation));
        var again = await ReadAsync(await team.Owner.PostAsJsonAsync(route, draft, Cancellation));
        var change = new { kind = "protocol", title = "Se cair", text = "Não levantar.", version = created["version"] };
        var changed = await ReadAsync(await team.Owner.PutAsJsonAsync($"{route}/{draft.id}", change, Cancellation));
        var stale = await team.Owner.PutAsJsonAsync($"{route}/{draft.id}", change with { title = "X" }, Cancellation);
        var forbidden = await team.Caregiver.PostAsJsonAsync(route, draft, Cancellation);
        var invalid = await team.Owner.PostAsJsonAsync(
            route, new { kind = "protocol", title = " ", text = "a" }, Cancellation);
        var seen = await RunToolAsync(team.Caregiver, team.PatientId, "get_plan", new { });

        Assert.Equal(created.ToJsonString(), again.ToJsonString());
        var problem = await AssertErrorAsync(stale, HttpStatusCode.Conflict, "conflict");
        Assert.Equal("Se cair", problem.GetProperty("current").GetProperty("title").GetString());
        await AssertErrorAsync(forbidden, HttpStatusCode.Forbidden, "forbidden");
        await AssertErrorAsync(invalid, HttpStatusCode.BadRequest, "validation");
        Assert.Contains("Se cair", seen.Result);
        var deleted = await team.Owner.DeleteAsync(
            $"{route}/{draft.id}?version={changed["version"]}", Cancellation);
        Assert.Equal(HttpStatusCode.NoContent, deleted.StatusCode);
        Assert.Empty((await GetAsync(team.Owner, Route(team.PatientId, "plan")))["notes"]!.AsArray());

        await team.Owner.PostAsync($"{Route(team.PatientId, "consent")}/revoke", null, Cancellation);
        await AssertErrorAsync(
            await team.Owner.PostAsJsonAsync(route, draft with { id = Guid.CreateVersion7() }, Cancellation),
            HttpStatusCode.Conflict, "consent_required");
    }

    [Fact]
    public async Task Historico_mostra_a_dose_e_a_observacao_que_mudaram()
    {
        var (owner, _) = await SignUpAsync();
        var patientId = await CreatePatientAsync(owner);
        var item = await AddItemAsync(owner, patientId, "medications", NewMedication(strength: "500 mg"));
        var changed = NewMedication(strength: "875 mg");
        changed["notes"] = "com água";

        await ReadAsync(await PutItemAsync(owner, patientId, "medications", item, changed));

        var entry = (await GetAsync(owner, Route(patientId, "plan/history"))).AsArray()[0]!;
        Assert.StartsWith("Losartana 500 mg: ", Text(entry, "before"));
        Assert.StartsWith("Losartana 875 mg: ", Text(entry, "after"));
        Assert.EndsWith("observação: com água", Text(entry, "after"));
    }

    [Fact]
    public async Task Vago_em_andamento_aparece_e_aceita_o_pedido()
    {
        var (owner, patientId, caregiver, _) = await CareTeamAsync(Role.Caregiver);
        _clock.Now += TimeSpan.FromSeconds(23);
        const string Agenda = "/api/v1/me/agenda?from=2030-01-01&to=2030-01-02";

        var gap = Assert.Single((await GetAsync(caregiver, Agenda))["open"]!.AsArray())!;
        var first = await ReadAsync(await VolunteerAsync(
            caregiver, patientId, NewRequest(Instant(gap, "start"), Instant(gap, "end"))));
        _clock.Now += TimeSpan.FromMinutes(2);
        var later = Assert.Single((await GetAsync(caregiver, Agenda))["open"]!.AsArray())!;
        var again = await ReadAsync(await VolunteerAsync(
            caregiver, patientId, NewRequest(Instant(later, "start"), Instant(later, "end"))));
        var answered = await AnswerAsync(owner, patientId, first, accept: true);

        Assert.Equal((Local(1, 23), Local(2, 0)), (Instant(gap, "start"), Instant(gap, "end")));
        Assert.Equal(Id(first), Id(again));
        Assert.True(answered.IsSuccessStatusCode, await answered.Content.ReadAsStringAsync(Cancellation));
    }

    [Fact]
    public async Task Atraso_passa_de_quem_encerra_o_turno_para_quem_continua()
    {
        var care = await CareAsync();
        await RunJobsAsync();
        Assert.NotEmpty(await PendingLateAsync(care.Caregiver));

        await ReadAsync(await EndAsync(care, NewEnd()));

        Assert.Empty(await PendingLateAsync(care.Caregiver));
        var next = await PendingLateAsync(care.Next);
        Assert.NotEmpty(next);
        await RunJobsAsync();
        Assert.Equal(next.Length, (await PendingLateAsync(care.Next)).Length);
        Assert.Empty(await PendingLateAsync(care.Caregiver));
    }

    [Fact]
    public async Task Dose_que_a_passagem_decidiu_nao_dar_nao_segue_como_atrasada()
    {
        var care = await CareAsync();
        _clock.Now = Local(1, 9, 15).ToUniversalTime();
        await RunJobsAsync();
        Assert.NotEmpty(await PendingLateAsync(care.Caregiver));

        await ReadAsync(await EndAsync(care, NewEnd(note: null, WontDo(care.Task(Morning), "Recusou"))));

        Assert.Empty(await PendingLateAsync(care.Next));
        Assert.Empty(await PendingLateAsync(care.Caregiver));
    }

    [Fact]
    public async Task Atraso_continua_com_alguem_quando_dois_turnos_esquecidos_se_encerram_juntos()
    {
        var care = await CareAsync();
        _clock.Now = Local(1, 7, 5).ToUniversalTime();
        await ReadAsync(await StartShiftAsync(care.Next, care.PatientId, NewStart()));
        _clock.Now = Local(1, 9, 15).ToUniversalTime();
        await RunJobsAsync();

        _clock.Now = Local(1, 19, 30).ToUniversalTime();
        await RunJobsAsync();

        Assert.Single((JsonNode[])[
            .. await PendingLateAsync(care.Caregiver), .. await PendingLateAsync(care.Next)]);
    }

    [Fact]
    public async Task Atraso_que_ja_subiu_ao_responsavel_fica_com_ele_depois_do_turno()
    {
        var care = await CareAsync();
        _clock.Now = Local(1, 7, 5).ToUniversalTime();
        var shift = await ReadAsync(await StartShiftAsync(care.Owner, care.PatientId, NewStart()));
        _clock.Now = Local(1, 10, 30).ToUniversalTime();
        await RunJobsAsync();

        await ReadAsync(await EndShiftAsync(care.Owner, care.PatientId, shift, NewEnd()));

        Assert.Single(await PendingLateAsync(care.Owner));
        Assert.Single(await PendingLateAsync(care.Caregiver));
    }

    [Fact]
    public async Task Vago_em_andamento_pode_ser_aprovado_mais_de_uma_hora_depois()
    {
        var (owner, patientId, caregiver, _) = await CareTeamAsync(Role.Caregiver);
        _clock.Now = Local(1, 11).ToUniversalTime();
        var request = await ReadAsync(await VolunteerAsync(
            caregiver, patientId, NewRequest(Local(1, 11), Local(2, 0))));
        _clock.Now = Local(1, 12, 30).ToUniversalTime();

        await ReadAsync(await AnswerAsync(owner, patientId, request, accept: true));

        await UsingDatabaseAsync(async database =>
        {
            var shift = await database.Shifts.SingleAsync(entity => entity.PatientId == patientId, Cancellation);
            Assert.Equal((Local(1, 12, 30), Local(2, 0)), (shift.PlannedStart, shift.PlannedEnd));
        });
    }

    [Fact]
    public async Task Passagem_nao_vai_para_quem_ja_encerrou_o_turno()
    {
        var care = await CareAsync();
        var brief = await ReadAsync(await StartShiftAsync(care.Next, care.PatientId, NewStart()));
        _clock.Now += TimeSpan.FromMinutes(1);
        var during = await GetAsync(care.Caregiver, Route(care.PatientId, "handoffs/draft"));
        await ReadAsync(await EndShiftAsync(care.Next, care.PatientId, brief, NewEnd()));
        _clock.Now += TimeSpan.FromMinutes(1);

        var after = await GetAsync(care.Caregiver, Route(care.PatientId, "handoffs/draft"));

        Assert.NotNull(during["to"]);
        Assert.Null(after["to"]);
    }

    private static async Task<JsonNode[]> PendingLateAsync(HttpClient client) =>
        [.. (await InboxAsync(client)).Where(item =>
            Text(item, "kind").StartsWith("late_") && item["pending"]!.GetValue<bool>())];

    [Fact]
    public async Task Registro_para_conferir_fica_pendente_enquanto_houver_contradicao()
    {
        var team = await TeamAsync();
        BeforeTheEveningDose();
        var taskId = await MedicationTaskAsync(team.Owner, team.PatientId);
        var skipped = NewDose(taskId, "notDone");
        skipped["reason"] = "Recusou";
        var taken = NewDose(taskId);
        taken["confirmDuplicate"] = true;
        var again = NewDose(taskId);
        again["confirmDuplicate"] = true;

        var first = await ReadAsync(await PostRecordAsync(team.Caregiver, team.PatientId, skipped));
        var second = await ReadAsync(await PostRecordAsync(team.Caregiver, team.PatientId, taken));
        var different = await OpenChecksAsync(team.Owner);
        var third = await ReadAsync(await PostRecordAsync(team.Caregiver, team.PatientId, again));
        var doubled = await OpenChecksAsync(team.Owner);
        await UndoRecordAsync(team.Caregiver, team.PatientId, third, _clock.Now);
        var back = await OpenChecksAsync(team.Owner);
        await UndoRecordAsync(team.Caregiver, team.PatientId, first, _clock.Now);

        Assert.Equal(["Registros diferentes da mesma dose: confira"], different);
        Assert.DoesNotContain("possibleDoubleDose", second["flags"]!.ToJsonString());
        Assert.Equal(["Possível dose dupla"], doubled);
        Assert.Equal(["Registros diferentes da mesma dose: confira"], back);
        Assert.Empty(await OpenChecksAsync(team.Owner));
    }

    [Fact]
    public async Task Responsavel_confere_o_registro_e_o_aviso_sai_da_caixa()
    {
        var team = await TeamAsync();
        BeforeTheEveningDose();
        var taskId = await MedicationTaskAsync(team.Owner, team.PatientId);
        var again = NewDose(taskId);
        again["confirmDuplicate"] = true;
        await ReadAsync(await PostRecordAsync(team.Caregiver, team.PatientId, NewDose(taskId)));
        await ReadAsync(await PostRecordAsync(team.Caregiver, team.PatientId, again));
        var notice = Assert.Single(
            await InboxAsync(team.Owner), item => Text(item, "kind") == "record_to_check");

        var done = await ActAsync(team.Owner, notice, "checked");

        Assert.Equal(["view", "checked"], notice["actions"]!.AsArray().Select(action => (string)action!));
        Assert.StartsWith("Você conferiu às ", Text(done, "outcome"));
        Assert.Empty(await OpenChecksAsync(team.Owner));
    }

    private static async Task<string[]> OpenChecksAsync(HttpClient client) =>
        [.. (await InboxAsync(client))
            .Where(item => Text(item, "kind") == "record_to_check" && item["pending"]!.GetValue<bool>())
            .Select(item => Text(item, "title"))];
}
