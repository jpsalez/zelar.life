using System.Net;
using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using Zelar.Api.Modules.Team;

namespace Zelar.Tests;

public sealed partial class PatientTests
{
    [Fact]
    public async Task C10_1_Reenvio_do_inicio_nao_duplica()
    {
        var (_, patientId, caregiver, caregiverId) = await CareTeamAsync(Role.Caregiver);
        var shiftId = await ScheduleShiftAsync(patientId, caregiverId, _clock.Now);
        var start = NewStart();
        var end = NewEnd();

        var first = await ReadAsync(await StartShiftAsync(caregiver, patientId, start));
        var again = await StartShiftAsync(caregiver, patientId, start);
        await ReadAsync(await EndShiftAsync(caregiver, patientId, first, end));
        var endedAgain = await EndShiftAsync(caregiver, patientId, first, end);

        Assert.Equal(HttpStatusCode.OK, again.StatusCode);
        Assert.Equal(shiftId, Id(await ReadAsync(again)));
        Assert.Equal(HttpStatusCode.OK, endedAgain.StatusCode);
        await UsingDatabaseAsync(async database => Assert.Equal(
            1, await database.Shifts.CountAsync(entity => entity.PatientId == patientId, Cancellation)));
    }

    [Fact]
    public async Task C10_Turno_escalado_iniciado_e_encerrado_pela_fila()
    {
        var (_, patientId, caregiver, caregiverId) = await CareTeamAsync(Role.Caregiver);
        var shiftId = await ScheduleShiftAsync(patientId, caregiverId, _clock.Now);
        var start = NewStart();
        var end = NewEnd();
        // O aparelho não conhece o id do turno da escala: encerra pelo id do início.
        end["id"] = start["id"]!.DeepClone();
        JsonObject[] items = [ShiftItem(patientId, start), ShiftItem(patientId, end, "update")];

        var first = await SendAsync(caregiver, items);
        var second = await SendAsync(caregiver, items);

        Assert.Equal(["accepted", "accepted"], first.Select(result => Text(result, "outcome")));
        Assert.Equal(["duplicate", "duplicate"], second.Select(result => Text(result, "outcome")));
        await UsingDatabaseAsync(async database => Assert.NotNull(
            (await database.Shifts.SingleAsync(entity => entity.Id == shiftId, Cancellation)).EndedAt));
    }

    [Fact]
    public async Task C10_Fim_real_apos_o_automatico_vale()
    {
        var (owner, _) = await SignUpAsync();
        var patientId = await CreatePatientAsync(owner);
        var shift = await ReadAsync(await StartShiftAsync(owner, patientId, NewStart()));
        _clock.Now = _clock.Now.AddHours(13);
        await RunJobsAsync();
        var (member, memberId) = await SignUpAsync();
        await AddMemberAsync(memberId, patientId, Role.Responsible);
        var end = NewEnd();
        end["endedAt"] = _clock.Now.AddHours(-3);

        var ended = (await ReadAsync(await EndShiftAsync(member, patientId, shift, end)))["shift"]!;

        Assert.Equal(_clock.Now.AddHours(-3), ended["endedAt"]!.GetValue<DateTimeOffset>());
        Assert.True(ended["autoClosed"]!.GetValue<bool>());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task C1_7_Perder_o_acesso_encerra_o_turno(bool leaves)
    {
        var (owner, patientId, caregiver, caregiverId) = await CareTeamAsync(Role.Caregiver);
        var shift = await ReadAsync(await StartShiftAsync(caregiver, patientId, NewStart()));
        _clock.Now = _clock.Now.AddMinutes(10);

        var response = leaves
            ? await caregiver.PostAsync(Route(patientId, "leave"), null, Cancellation)
            : await owner.DeleteAsync(Route(patientId, $"members/{caregiverId}"), Cancellation);

        Assert.True(response.IsSuccessStatusCode);
        await UsingDatabaseAsync(async database =>
        {
            var saved = await database.Shifts.SingleAsync(entity => entity.Id == Id(shift), Cancellation);
            Assert.Equal(_clock.Now, saved.EndedAt);
            Assert.True(saved.AutoClosed);
        });
    }

    [Fact]
    public async Task C10_7_Turno_lancado_antes_da_remocao_e_aceito_e_encerrado()
    {
        var (owner, patientId, caregiver, caregiverId) = await CareTeamAsync(Role.Caregiver);
        var start = NewStart();
        var removedAt = _clock.Now.AddMinutes(5);
        _clock.Now = removedAt;
        await owner.DeleteAsync(Route(patientId, $"members/{caregiverId}"), Cancellation);
        _clock.Now = removedAt.AddMinutes(5);

        var result = Assert.Single(await SendAsync(caregiver, ShiftItem(patientId, start)));

        Assert.Equal("accepted", Text(result, "outcome"));
        await UsingDatabaseAsync(async database => Assert.Equal(
            removedAt,
            (await database.Shifts.SingleAsync(entity => entity.PatientId == patientId, Cancellation)).EndedAt));
    }

    [Fact]
    public async Task C1_5_Sem_consentimento_nao_inicia_mas_encerra()
    {
        var (owner, _) = await SignUpAsync();
        var patientId = await CreatePatientAsync(owner);
        var shift = await ReadAsync(await StartShiftAsync(owner, patientId, NewStart()));
        await owner.PostAsync(Route(patientId, "consent/revoke"), null, Cancellation);

        var ended = await EndShiftAsync(owner, patientId, shift, NewEnd());
        var refused = await StartShiftAsync(owner, patientId, NewStart());

        Assert.Equal(HttpStatusCode.OK, ended.StatusCode);
        await AssertErrorAsync(refused, HttpStatusCode.Conflict, "consent_required");
    }

    [Fact]
    public async Task C10_3_Relogio_divergente_marca_o_turno()
    {
        var (owner, _) = await SignUpAsync();
        var patientId = await CreatePatientAsync(owner);

        var result = Assert.Single(
            await SendAtAsync(owner, _clock.Now.AddMinutes(6), ShiftItem(patientId, NewStart())));

        Assert.Equal("""["checkTime"]""", result["flags"]!.ToJsonString());
    }

    [Fact]
    public async Task C5_5_Sincronizacao_do_cuidador_traz_so_os_proprios_turnos()
    {
        var (owner, patientId, caregiver, _) = await CareTeamAsync(Role.Caregiver);
        var own = await ReadAsync(await StartShiftAsync(caregiver, patientId, NewStart()));
        var other = await ReadAsync(await StartShiftAsync(owner, patientId, NewStart()));

        var seenByCaregiver = await GetAsync(caregiver, Changes(patientId));
        var seenByOwner = await GetAsync(owner, Changes(patientId));

        Assert.Equal([Id(own)], seenByCaregiver["shifts"]!.AsArray().Select(shift => Id(shift!)));
        Assert.Equal(
            new[] { Id(own), Id(other) }.Order(), seenByOwner["shifts"]!.AsArray().Select(shift => Id(shift!)).Order());
    }

    [Fact]
    public async Task C10_Fim_muito_depois_do_automatico_fica_no_limite()
    {
        var (owner, _) = await SignUpAsync();
        var patientId = await CreatePatientAsync(owner);
        var shift = await ReadAsync(await StartShiftAsync(owner, patientId, NewStart()));
        var limit = _clock.Now.AddHours(12);
        _clock.Now = limit;
        await RunJobsAsync();
        var (member, memberId) = await SignUpAsync();
        await AddMemberAsync(memberId, patientId, Role.Responsible);
        _clock.Now = limit.AddMinutes(10);

        var ended = (await ReadAsync(await EndShiftAsync(member, patientId, shift, NewEnd())))["shift"]!;

        Assert.Equal(limit, ended["endedAt"]!.GetValue<DateTimeOffset>());
    }

    [Fact]
    public async Task C10_7_Inicio_antigo_enviado_apos_a_remocao_respeita_o_limite()
    {
        var (owner, patientId, caregiver, caregiverId) = await CareTeamAsync(Role.Caregiver);
        var start = NewStart();
        start["startedAt"] = _clock.Now.AddDays(-5);
        start["createdAt"] = _clock.Now.AddDays(-5);
        await owner.DeleteAsync(Route(patientId, $"members/{caregiverId}"), Cancellation);

        var result = Assert.Single(await SendAsync(caregiver, ShiftItem(patientId, start)));

        Assert.Equal("accepted", Text(result, "outcome"));
        await UsingDatabaseAsync(async database => Assert.Equal(
            _clock.Now.AddDays(-5).AddHours(12),
            (await database.Shifts.SingleAsync(entity => entity.PatientId == patientId, Cancellation)).EndedAt));
    }

    [Fact]
    public async Task C10_7_Turno_em_outro_paciente_nao_recusa_o_inicio_antigo()
    {
        var (owner, patientId, caregiver, caregiverId) = await CareTeamAsync(Role.Caregiver);
        var (otherOwner, _) = await SignUpAsync();
        var otherPatientId = await CreatePatientAsync(otherOwner);
        await AddMemberAsync(caregiverId, otherPatientId, Role.Caregiver);
        var start = NewStart();
        _clock.Now = _clock.Now.AddMinutes(5);
        await owner.DeleteAsync(Route(patientId, $"members/{caregiverId}"), Cancellation);
        await ReadAsync(await StartShiftAsync(caregiver, otherPatientId, NewStart()));

        var result = Assert.Single(await SendAsync(caregiver, ShiftItem(patientId, start)));

        Assert.Equal("accepted", Text(result, "outcome"));
    }

    [Fact]
    public async Task C10_3_Relogio_adiantado_no_inicio_nao_prende_no_turno()
    {
        var (owner, _) = await SignUpAsync();
        var patientId = await CreatePatientAsync(owner);
        var start = NewStart();
        start["startedAt"] = _clock.Now.AddHours(3);
        start["createdAt"] = _clock.Now.AddHours(3);
        var shift = await ReadAsync(await StartShiftAsync(owner, patientId, start));

        var ended = (await ReadAsync(await EndShiftAsync(owner, patientId, shift, NewEnd())))["shift"]!;

        Assert.Equal(_clock.Now, shift["startedAt"]!.GetValue<DateTimeOffset>());
        Assert.Equal(_clock.Now, ended["endedAt"]!.GetValue<DateTimeOffset>());
    }

    [Theory]
    [InlineData(Role.Caregiver, false)]
    [InlineData(Role.Responsible, true)]
    public async Task C3_6_Inicio_de_mais_de_24h_so_o_responsavel(Role role, bool accepted)
    {
        var (_, patientId, member, _) = await CareTeamAsync(role);
        var start = NewStart();
        start["startedAt"] = _clock.Now.AddHours(-25);

        var response = await StartShiftAsync(member, patientId, start);

        if (accepted)
        {
            Assert.Equal(HttpStatusCode.Created, response.StatusCode);
            return;
        }

        await AssertErrorAsync(response, HttpStatusCode.Conflict, "retroactive_limit");
    }

    [Fact]
    public async Task C3_4_Correcao_de_hora_recalcula_fora_do_turno()
    {
        var (owner, _) = await SignUpAsync();
        var patientId = await CreatePatientAsync(owner);
        await ReadAsync(await StartShiftAsync(owner, patientId, NewStart()));
        var saved = await ReadAsync(await PostRecordAsync(owner, patientId, NewRecord()));
        var change = NewChange(saved);
        change["at"] = _clock.Now.AddHours(-1);

        var corrected = await ReadAsync(await PutRecordAsync(owner, patientId, saved, change));

        Assert.False(saved["offShift"]!.GetValue<bool>());
        Assert.True(corrected["offShift"]!.GetValue<bool>());
    }

    [Fact]
    public async Task C3_4_Registro_durante_o_turno_perde_a_marca_fora_do_turno()
    {
        var (owner, _) = await SignUpAsync();
        var patientId = await CreatePatientAsync(owner);

        var before = await ReadAsync(await PostRecordAsync(owner, patientId, NewRecord()));
        await ReadAsync(await StartShiftAsync(owner, patientId, NewStart()));
        var during = await ReadAsync(await PostRecordAsync(owner, patientId, NewRecord()));

        Assert.True(before["offShift"]!.GetValue<bool>());
        Assert.False(during["offShift"]!.GetValue<bool>());
    }
}
