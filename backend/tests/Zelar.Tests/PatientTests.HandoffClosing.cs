using System.Net;
using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using Zelar.Api.Modules.Records;

namespace Zelar.Tests;

public sealed partial class PatientTests
{
    [Fact]
    public async Task C5_3_Turno_esquecido_gera_passagem_do_sistema()
    {
        var care = await CareAsync();

        await ForgetShiftAsync();

        var handoff = await ToReceiveAsync(care.Owner, care.PatientId);
        Assert.True(handoff["closedBySystem"]!.GetValue<bool>());
        Assert.Null(handoff["closedBy"]);
        Assert.Null(handoff["note"]);
        var pending = Assert.Single(handoff["pending"]!.AsArray())!;
        Assert.Equal(care.Task(Morning), Text(pending, "id"));
        Assert.Equal("pass", Text(pending["decision"]!, "decision"));
    }

    [Fact]
    public async Task C5_3_Job_duas_vezes_nao_repete()
    {
        var care = await CareAsync();

        await ForgetShiftAsync();
        await RunJobsAsync();

        await UsingDatabaseAsync(async database => Assert.Equal(
            1, await database.Handoffs.CountAsync(entity => entity.PatientId == care.PatientId, Cancellation)));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task C10_1_Reenvio_do_encerramento_nao_duplica(bool anotherCreatedAt)
    {
        var care = await CareAsync();
        var end = NewEnd(note: "Recado", WontDo(care.Task(Morning), "Recusou"));
        var first = await ReadAsync(await EndAsync(care, end));
        if (anotherCreatedAt)
        {
            end["createdAt"] = _clock.Now.AddSeconds(1);
        }

        var again = await ReadAsync(await EndAsync(care, end));

        Assert.Equal(Id(first["handoff"]!), Id(again["handoff"]!));
        Assert.Equal(["medication_missed", "shift_off_schedule"], await NoticeKindsAsync(care.Owner));
        await UsingDatabaseAsync(async database => Assert.Equal(
            1, await database.CareRecords.CountAsync(entity => entity.PatientId == care.PatientId, Cancellation)));
    }

    [Fact]
    public async Task C10_Recado_apos_encerramento_automatico_nao_se_perde()
    {
        var care = await CareAsync();
        await ForgetShiftAsync();
        await ReadAsync(await StartShiftAsync(care.Next, care.PatientId, NewStart()));
        var automatic = await ToReceiveAsync(care.Next, care.PatientId);
        await ReadHandoffAsync(care.Next, care, automatic);

        var end = NewEnd(note: "Dormiu cedo");
        end["endedAt"] = _clock.Now.AddHours(-5);
        var late = (await ReadAsync(await EndAsync(care, end)))["handoff"]!;

        Assert.Equal(Id(automatic), Id(late));
        Assert.Equal("Dormiu cedo", Text(late, "note"));
        Assert.True(late["closedBySystem"]!.GetValue<bool>());
        Assert.Equal(_clock.Now.AddHours(-5), late["shiftEnd"]!.GetValue<DateTimeOffset>());
        Assert.Null((await ToReceiveAsync(care.Next, care.PatientId))["readAt"]);
    }

    [Fact]
    public async Task Nao_sera_feito_sem_motivo_e_recusado_e_nada_encerra()
    {
        var care = await CareAsync();

        var response = await EndAsync(care, NewEnd(note: null, WontDo(care.Task(Morning), " ")));

        await AssertErrorAsync(response, HttpStatusCode.Conflict, "reason_required");
        Assert.Equal(Id(care.Shift), Id(await GetAsync(care.Caregiver, ActiveShift)));
        await UsingDatabaseAsync(async database => Assert.False(
            await database.Handoffs.AnyAsync(entity => entity.PatientId == care.PatientId, Cancellation)));
    }

    [Fact]
    public async Task Nao_sera_feito_de_tarefa_que_nao_existe_recusa_a_passagem()
    {
        var care = await CareAsync();

        var response = await EndAsync(care, NewEnd(note: null, WontDo($"{Guid.NewGuid()}|{Morning}", "Recusou")));

        await AssertErrorAsync(response, HttpStatusCode.Conflict, "handoff_outdated");
    }

    [Fact]
    public async Task Pendencia_passa_adiante_e_a_ja_registrada_e_ignorada()
    {
        var care = await CareAsync();
        await ReadAsync(await EndAsync(care, NewEnd()));
        await ReadAsync(await StartShiftAsync(care.Next, care.PatientId, NewStart()));
        await ReadAsync(await PostRecordAsync(care.Owner, care.PatientId, NewDose(care.Task(Morning))));
        var end = NewEnd(note: null, WontDo(care.Task(Morning), "Recusou"));

        var handoff = (await ReadAsync(await EndShiftAsync(
            care.Next, care.PatientId, await GetAsync(care.Next, ActiveShift), end)))["handoff"]!;

        Assert.Equal([care.Task(Evening)], handoff["pending"]!.AsArray().Select(pending => Text(pending!, "id")));
        await UsingDatabaseAsync(async database => Assert.Equal(
            RecordStatus.Done,
            (await database.CareRecords.SingleAsync(entity => entity.PatientId == care.PatientId, Cancellation))
                .Status));
    }

    [Fact]
    public async Task C10_1_Registro_e_nao_sera_feito_ao_mesmo_tempo_deixam_um_so()
    {
        var care = await CareAsync();
        var end = NewEnd(note: null, WontDo(care.Task(Morning), "Recusou"));

        await RaceAsync(
            care.PatientId, () => PostRecordAsync(care.Owner, care.PatientId, NewDose(care.Task(Morning))),
            () => EndAsync(care, end));

        await UsingDatabaseAsync(async database => Assert.Equal(
            1, await database.CareRecords.CountAsync(entity => entity.PatientId == care.PatientId, Cancellation)));
    }

    [Fact]
    public async Task C1_5_Sem_consentimento_encerra_mas_nao_grava_recado()
    {
        var care = await CareAsync();
        await care.Owner.PostAsync($"{Route(care.PatientId, "consent")}/revoke", null, Cancellation);

        var refused = await EndAsync(care, NewEnd(note: "Recado"));
        var accepted = await EndAsync(care, NewEnd());

        await AssertErrorAsync(refused, HttpStatusCode.Conflict, "consent_required");
        Assert.Equal(HttpStatusCode.OK, accepted.StatusCode);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(366 * 24)]
    public async Task C10_3_Fim_a_frente_do_servidor_e_gravado_como_agora(int hoursAhead)
    {
        var care = await CareAsync();
        var end = NewEnd(note: null, WontDo(care.Task(Morning), "Recusou"));
        end["endedAt"] = _clock.Now.AddHours(hoursAhead);
        end["createdAt"] = _clock.Now.AddHours(hoursAhead);

        var ended = await ReadAsync(await EndAsync(care, end));

        Assert.Equal(_clock.Now, ended["shift"]!["endedAt"]!.GetValue<DateTimeOffset>());
        Assert.Equal(_clock.Now, ended["handoff"]!["shiftEnd"]!.GetValue<DateTimeOffset>());
        await UsingDatabaseAsync(async database =>
        {
            Assert.True((await database.Shifts.SingleAsync(shift => shift.Id == Id(care.Shift), Cancellation))
                .CheckTime);
            Assert.Equal(
                _clock.Now,
                (await database.CareRecords.SingleAsync(entity => entity.PatientId == care.PatientId, Cancellation))
                    .At);
        });
    }

    [Theory]
    [InlineData(2, 2)]
    [InlineData(60, 0)]
    public async Task C10_3_Registro_de_aparelho_adiantado_entra_no_resumo(int minutesAhead, int shiftEndsAhead)
    {
        var care = await CareAsync();
        var deviceNow = _clock.Now.AddMinutes(minutesAhead);
        var incident = NewRecord("incident", at: deviceNow);
        incident["createdAt"] = deviceNow;
        await ReadAsync(await PostRecordAsync(care.Caregiver, care.PatientId, incident));
        var end = NewEnd();
        end["endedAt"] = deviceNow;
        end["createdAt"] = deviceNow;

        var handoff = (await ReadAsync(await EndAsync(care, end)))["handoff"]!;

        Assert.Contains("queda", Text(handoff, "summary"));
        Assert.Equal(
            _clock.Now.AddMinutes(shiftEndsAhead), handoff["shiftEnd"]!.GetValue<DateTimeOffset>());
    }

    [Fact]
    public async Task Fim_tardio_nao_traz_para_o_resumo_o_que_passa_do_limite()
    {
        var care = await CareAsync();
        await ForgetShiftAsync();
        await ReadAsync(await PostRecordAsync(care.Owner, care.PatientId, NewRecord("incident")));

        var handoff = (await ReadAsync(await EndAsync(care, NewEnd())))["handoff"]!;

        Assert.DoesNotContain("queda", Text(handoff, "summary"));
    }

    [Fact]
    public async Task Fim_real_atrasado_nao_herda_pendencia_de_passagem_posterior()
    {
        var care = await CareAsync();
        var shift = await ReadAsync(await StartShiftAsync(care.Next, care.PatientId, NewStart()));
        await ReadAsync(await EndShiftAsync(care.Next, care.PatientId, shift, NewEnd()));
        var end = NewEnd();
        end["endedAt"] = _clock.Now.AddHours(-13);

        var handoff = (await ReadAsync(await EndAsync(care, end)))["handoff"]!;

        Assert.Equal([care.Task(Morning)], PendingIds(handoff));
    }

    [Fact]
    public async Task Leitura_anterior_ao_recado_tardio_nao_conta()
    {
        var care = await CareAsync();
        await ForgetShiftAsync();
        await ReadAsync(await StartShiftAsync(care.Next, care.PatientId, NewStart()));
        var automatic = await ToReceiveAsync(care.Next, care.PatientId);
        var read = new JsonObject { ["id"] = Id(automatic), ["readAt"] = _clock.Now };
        _clock.Now = _clock.Now.AddMinutes(1);
        var end = NewEnd(note: "Dormiu cedo");
        end["endedAt"] = _clock.Now.AddHours(-5);
        await ReadAsync(await EndAsync(care, end));

        await SendAsync(care.Next, HandoffItem(care.PatientId, read, "update"));

        Assert.Null((await ToReceiveAsync(care.Next, care.PatientId))["readAt"]);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Pendencia_de_item_suspenso_ou_excluido_nao_e_carregada(bool isDeleted)
    {
        var care = await CareAsync();
        await ReadAsync(await EndAsync(care, NewEnd()));
        _clock.Now = _clock.Now.AddMinutes(1);
        var route = Route(care.PatientId, $"plan/medications/{Id(care.Medication)}");
        var version = care.Medication["version"]!.GetValue<uint>();
        var response = isDeleted
            ? await care.Owner.DeleteAsync($"{route}?version={version}", Cancellation)
            : await care.Owner.PostAsJsonAsync($"{route}/suspend", new { reason = "Alta", version }, Cancellation);
        Assert.True(response.IsSuccessStatusCode);
        var shift = await ReadAsync(await StartShiftAsync(care.Next, care.PatientId, NewStart()));

        var handoff = (await ReadAsync(
            await EndShiftAsync(care.Next, care.PatientId, shift, NewEnd())))["handoff"]!;

        Assert.Empty(PendingIds(handoff));
    }

    [Fact]
    public async Task Pendencia_com_mais_de_24h_deixa_de_ser_carregada()
    {
        var care = await CareAsync();
        await ReadAsync(await EndAsync(care, NewEnd()));
        await ReadAsync(await StartShiftAsync(care.Next, care.PatientId, NewStart()));

        _clock.Now = _clock.Now.AddHours(12);
        await RunJobsAsync();

        await UsingDatabaseAsync(async database => Assert.Equal(
            [care.Task(Evening), care.Task("2030-01-02|08:00")],
            (await database.Handoffs.SingleAsync(
                handoff => handoff.PatientId == care.PatientId && handoff.ClosedBySystem, Cancellation))
                .Pending.Select(pending => pending.Id)));
    }

    private static IEnumerable<string> PendingIds(JsonNode handoff) =>
        handoff["pending"]!.AsArray().Select(pending => Text(pending!, "id"));

    /// <summary>O job encerra o turno sem fim previsto, 12 h depois do início.</summary>
    private async Task ForgetShiftAsync()
    {
        var evening = _clock.Now;
        _clock.Now = evening.AddHours(-3);
        await RunJobsAsync();
        _clock.Now = evening;
    }
}
