using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using Zelar.Api.Modules.Shifts;
using Zelar.Api.Modules.Team;

namespace Zelar.Tests;

/// <summary>O relógio começa em 1/1/2030, terça, às 23:00 de São Paulo.</summary>
public sealed partial class PatientTests
{
    [Fact]
    public async Task C5_1_So_cuidador_e_escalado()
    {
        var (owner, patientId, _, _) = await CareTeamAsync(Role.Caregiver);
        var (_, familyId) = await AddNewMemberAsync(patientId, Role.Family);

        var response = await PostShiftAsync(owner, patientId, NewShift(familyId, Local(3, 8), Local(3, 16)));

        await AssertErrorAsync(response, HttpStatusCode.Conflict, "not_a_caregiver");
    }

    [Fact]
    public async Task C5_6_Escala_nasce_sem_confirmacao_e_o_escalado_confirma()
    {
        var (owner, patientId, caregiver, caregiverId) = await CareTeamAsync(Role.Caregiver);
        var shift = await ScheduleAsync(owner, patientId, NewShift(caregiverId, Local(3, 8), Local(3, 16)));

        var byOwner = await ConfirmAsync(owner, patientId, shift);
        var confirmed = await ReadAsync(await ConfirmAsync(caregiver, patientId, shift));
        var again = await ConfirmAsync(caregiver, patientId, shift);

        Assert.Equal("awaiting_confirmation", Text(shift, "status"));
        await AssertErrorAsync(byOwner, HttpStatusCode.Forbidden, "forbidden");
        Assert.Equal("scheduled", Text(confirmed, "status"));
        Assert.Equal(HttpStatusCode.OK, again.StatusCode);
    }

    [Fact]
    public async Task C5_6_Responsavel_que_se_escala_ja_confirma()
    {
        var (owner, ownerId) = await SignUpAsync();
        var patientId = await CreatePatientAsync(owner);
        await UsingDatabaseAsync(async database =>
        {
            var membership = await database.Memberships.SingleAsync(entity => entity.UserId == ownerId, Cancellation);
            membership.Roles = [Role.Responsible, Role.Caregiver];
            await database.SaveChangesAsync(Cancellation);
        });

        var shift = await ScheduleAsync(owner, patientId, NewShift(ownerId, Local(3, 8), Local(3, 16)));

        Assert.Equal("scheduled", Text(shift, "status"));
    }

    [Fact]
    public async Task C5_4_Noturno_pertence_ao_dia_do_inicio()
    {
        var (owner, patientId, _, caregiverId) = await CareTeamAsync(Role.Caregiver);

        var shift = await ScheduleAsync(owner, patientId, NewShift(caregiverId, Local(3, 22), Local(4, 6)));
        var schedule = await GetScheduleAsync(owner, patientId, 4, 5);

        Assert.Equal(Id(shift), Id(Assert.Single(schedule["shifts"]!.AsArray())!));
        var gap = Assert.Single(schedule["gaps"]!.AsArray())!;
        Assert.Equal(Local(4, 6), Instant(gap, "start"));
        Assert.Equal(Local(5, 0), Instant(gap, "end"));
        await UsingDatabaseAsync(async database => Assert.Equal(
            new DateOnly(2030, 1, 3),
            (await database.Shifts.SingleAsync(entity => entity.Id == Id(shift), Cancellation)).LocalDate));
    }

    [Fact]
    public async Task C5_5_Cuidador_ve_vagos_sem_nomes()
    {
        var (owner, patientId, caregiver, _) = await CareTeamAsync(Role.Caregiver);
        var (_, otherId) = await AddNewMemberAsync(patientId, Role.Caregiver);
        await ScheduleAsync(owner, patientId, NewShift(otherId, Local(3, 8), Local(3, 16)));

        var full = await caregiver.GetAsync(Route(patientId, "schedule?from=2030-01-03&to=2030-01-04"), Cancellation);
        var agenda = await GetAsync(caregiver, "/api/v1/me/agenda?from=2030-01-03&to=2030-01-04");

        await AssertErrorAsync(full, HttpStatusCode.Forbidden, "forbidden");
        Assert.Empty(agenda["shifts"]!.AsArray());
        Assert.Equal(
            [(Local(3, 0), Local(3, 8)), (Local(3, 16), Local(4, 0))],
            agenda["open"]!.AsArray().Select(gap => (Instant(gap!, "start"), Instant(gap!, "end"))));
        Assert.Equal(
            ["end", "patientId", "patientName", "start"],
            agenda["open"]![0]!.AsObject().Select(field => field.Key).Order());
    }

    [Theory]
    [InlineData("", "validation")]
    [InlineData("?from=2030-01-03&to=2030-03-07", "validation")]
    public async Task Periodo_invalido_da_escala_e_recusado(string query, string code)
    {
        var (owner, _) = await SignUpAsync();
        var patientId = await CreatePatientAsync(owner);

        var response = await owner.GetAsync(Route(patientId, $"schedule{query}"), Cancellation);

        await AssertErrorAsync(response, HttpStatusCode.BadRequest, code);
    }

    [Theory]
    [InlineData("""{"kind":"weekdays","days":[]}""")]
    [InlineData("""{"kind":"rotation","hoursOn":12,"hoursOff":30}""")]
    [InlineData("""{"kind":"every_n_days","every":0}""")]
    [InlineData("""{"kind":"monthly"}""")]
    [InlineData("{}")]
    public async Task Repeticao_invalida_e_recusada(string repeat)
    {
        var (owner, patientId, _, caregiverId) = await CareTeamAsync(Role.Caregiver);

        var response = await PostShiftAsync(
            owner, patientId, NewShift(caregiverId, Local(3, 8), Local(3, 16), repeat));

        await AssertErrorAsync(response, HttpStatusCode.BadRequest, "validation");
    }

    [Fact]
    public async Task Mesma_pessoa_sobreposta_e_recusada_e_pessoas_diferentes_podem()
    {
        var (owner, patientId, _, caregiverId) = await CareTeamAsync(Role.Caregiver);
        var (_, otherId) = await AddNewMemberAsync(patientId, Role.Caregiver);
        await ScheduleAsync(owner, patientId, NewShift(caregiverId, Local(3, 8), Local(3, 16)));

        var same = await PostShiftAsync(owner, patientId, NewShift(caregiverId, Local(3, 15), Local(3, 20)));
        var series = await PostShiftAsync(owner, patientId, NewShift(caregiverId, Local(2, 9), Local(2, 10), Daily));
        var other = await PostShiftAsync(owner, patientId, NewShift(otherId, Local(3, 15), Local(3, 20)));

        await AssertErrorAsync(same, HttpStatusCode.BadRequest, "validation");
        await AssertErrorAsync(series, HttpStatusCode.BadRequest, "validation");
        Assert.Equal(HttpStatusCode.Created, other.StatusCode);
        await UsingDatabaseAsync(async database => Assert.False(
            await database.ShiftSeries.AnyAsync(entity => entity.PatientId == patientId, Cancellation)));
    }

    [Fact]
    public async Task Serie_vai_90_dias_e_o_job_avanca_sem_duplicar()
    {
        var (owner, patientId, _, caregiverId) = await CareTeamAsync(Role.Caregiver);

        var created = await ReadAsync(await PostShiftAsync(
            owner, patientId, NewShift(caregiverId, Local(2, 8), Local(2, 16), Daily)));
        await RunJobsAsync();
        await RunJobsAsync();
        var first = await CountShiftsAsync(patientId);
        _clock.Now = _clock.Now.AddDays(1);
        await RunJobsAsync();
        await RunJobsAsync();

        // De 2/1 a 1/4: hoje mais 90 dias.
        Assert.Equal(90, created.AsArray().Count);
        Assert.Equal("daily", created[0]!["repeat"]!["kind"]!.GetValue<string>());
        Assert.Equal((90, 91), (first, await CountShiftsAsync(patientId)));
    }

    [Fact]
    public async Task Editar_so_este_sai_da_serie_e_o_job_nao_recria()
    {
        var (owner, patientId, _, caregiverId) = await CareTeamAsync(Role.Caregiver);
        var created = await SeriesAsync(owner, patientId, caregiverId);
        var change = NewShift(caregiverId, Local(3, 10), Local(3, 18), Daily);
        change["version"] = created[1]!["version"]!.DeepClone();

        var edited = await ReadAsync(await PutShiftAsync(owner, patientId, created[1]!, change));
        var stale = await PutShiftAsync(owner, patientId, created[1]!, change);
        var day = await GetScheduleAsync(owner, patientId, 3, 4);
        _clock.Now = _clock.Now.AddDays(1);
        await RunJobsAsync();

        var single = Assert.Single(edited.AsArray())!;
        Assert.Null(single["seriesId"]);
        Assert.Equal(Local(3, 10), Instant(single, "start"));
        await AssertErrorAsync(stale, HttpStatusCode.Conflict, "conflict");
        Assert.Equal([Id(single)], day["shifts"]!.AsArray().Select(shift => Id(shift!)));
        // Os 89 da série, o avulso e o dia que entrou no horizonte.
        Assert.Equal(91, await CountShiftsAsync(patientId));
    }

    [Fact]
    public async Task Editar_este_e_os_proximos_corta_a_serie_e_cria_outra()
    {
        var (owner, patientId, _, caregiverId) = await CareTeamAsync(Role.Caregiver);
        var created = await SeriesAsync(owner, patientId, caregiverId);
        var change = NewShift(caregiverId, Local(3, 10), Local(3, 18), Daily);
        change["version"] = created[1]!["version"]!.DeepClone();

        var edited = await ReadAsync(await PutShiftAsync(owner, patientId, created[1]!, change, "following"));
        var schedule = await GetScheduleAsync(owner, patientId, 2, 5);
        _clock.Now = _clock.Now.AddDays(1);
        await RunJobsAsync();

        Assert.Equal(
            [Local(2, 8), Local(3, 10), Local(4, 10)],
            schedule["shifts"]!.AsArray().Select(shift => Instant(shift!, "start")));
        Assert.Equal("2030-01-02", schedule["shifts"]![0]!["until"]!.GetValue<string>());
        Assert.NotEqual(created[0]!["seriesId"]!.GetValue<Guid>(), edited[0]!["seriesId"]!.GetValue<Guid>());
    }

    [Fact]
    public async Task Editar_os_proximos_depois_de_so_este_pula_o_dia_ocupado()
    {
        var (owner, patientId, _, caregiverId) = await CareTeamAsync(Role.Caregiver);
        var created = await SeriesAsync(owner, patientId, caregiverId);
        var single = NewShift(caregiverId, Local(3, 17), Local(3, 20));
        single["version"] = created[1]!["version"]!.DeepClone();
        await ReadAsync(await PutShiftAsync(owner, patientId, created[1]!, single));
        var change = NewShift(caregiverId, Local(2, 9), Local(2, 18), Daily);
        change["version"] = created[0]!["version"]!.DeepClone();

        await ReadAsync(await PutShiftAsync(owner, patientId, created[0]!, change, "following"));

        var schedule = await GetScheduleAsync(owner, patientId, 2, 5);
        Assert.Equal(
            [Local(2, 9), Local(3, 17), Local(4, 9)],
            schedule["shifts"]!.AsArray().Select(shift => Instant(shift!, "start")));
    }

    [Fact]
    public async Task Editar_os_proximos_nao_recria_dias_cancelados()
    {
        var (owner, patientId, caregiver, caregiverId) = await CareTeamAsync(Role.Caregiver);
        var created = await SeriesAsync(owner, patientId, caregiverId);
        await DeleteShiftAsync(owner, patientId, created[1]!);
        await DeclineAsync(caregiver, patientId, created[2]!);
        var change = NewShift(caregiverId, Local(2, 9), Local(2, 17), Daily);
        change["version"] = created[0]!["version"]!.DeepClone();

        await ReadAsync(await PutShiftAsync(owner, patientId, created[0]!, change, "following"));

        var schedule = await GetScheduleAsync(owner, patientId, 2, 6);
        Assert.Equal(
            [Local(2, 9), Local(5, 9)], schedule["shifts"]!.AsArray().Select(shift => Instant(shift!, "start")));
    }

    [Fact]
    public async Task Geracao_da_serie_nao_recua()
    {
        var (_, patientId, _, caregiverId) = await CareTeamAsync(Role.Caregiver);
        var ahead = new DateOnly(2030, 6, 1);

        await UsingDatabaseAsync(async database =>
        {
            var series = DailySeries(patientId, caregiverId);
            series.Until = null;
            series.GeneratedThrough = ahead;
            var patient = await database.Patients.SingleAsync(entity => entity.Id == patientId, Cancellation);

            var (added, _) = await SeriesGenerator.GenerateAsync(
                database, series, patient, _clock.Now, Cancellation);

            Assert.Empty(added);
            Assert.Equal(ahead, series.GeneratedThrough);
        });
    }

    [Theory]
    [InlineData("this", 89)]
    [InlineData("following", 1)]
    public async Task Turno_cancelado_nao_e_recriado(string scope, int left)
    {
        var (owner, patientId, _, caregiverId) = await CareTeamAsync(Role.Caregiver);
        var created = await SeriesAsync(owner, patientId, caregiverId);

        var first = await DeleteShiftAsync(owner, patientId, created[1]!, scope);
        var again = await DeleteShiftAsync(owner, patientId, created[1]!, scope);
        await RunJobsAsync();

        Assert.Equal(HttpStatusCode.NoContent, first.StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, again.StatusCode);
        Assert.Equal(left, await CountShiftsAsync(patientId));
    }

    [Fact]
    public async Task Turno_iniciado_ou_passado_nao_muda()
    {
        var (owner, patientId, caregiver, caregiverId) = await CareTeamAsync(Role.Caregiver);
        var past = Reference(await ScheduleShiftAsync(patientId, caregiverId, _clock.Now.AddDays(-2)));
        var started = await ScheduleAsync(
            owner, patientId, NewShift(caregiverId, _clock.Now, _clock.Now.AddMinutes(30)));
        await ReadAsync(await StartShiftAsync(caregiver, patientId, NewStart()));

        foreach (var shift in new[] { past, started })
        {
            await AssertErrorAsync(
                await DeleteShiftAsync(owner, patientId, shift), HttpStatusCode.Conflict, "shift_locked");
            await AssertErrorAsync(
                await DeclineAsync(caregiver, patientId, shift), HttpStatusCode.Conflict, "shift_locked");
        }

        await AssertErrorAsync(
            await ConfirmAsync(caregiver, patientId, past), HttpStatusCode.Conflict, "shift_not_pending");
    }

    [Fact]
    public async Task C5_6_Nao_posso_volta_a_vago()
    {
        var (owner, patientId, caregiver, caregiverId) = await CareTeamAsync(Role.Caregiver);
        var shift = await ScheduleAsync(owner, patientId, NewShift(caregiverId, Local(3, 0), Local(4, 0)));

        var first = await DeclineAsync(caregiver, patientId, shift);
        var again = await DeclineAsync(caregiver, patientId, shift);
        var schedule = await GetScheduleAsync(owner, patientId, 3, 4);

        Assert.Equal(HttpStatusCode.NoContent, first.StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, again.StatusCode);
        Assert.Empty(schedule["shifts"]!.AsArray());
        Assert.Single(schedule["gaps"]!.AsArray());
        Assert.Equal(["shift_off_schedule"], await NoticeKindsAsync(owner));
    }

    [Fact]
    public async Task C5_6_Nao_posso_nos_seguintes_vale_para_a_serie()
    {
        var (owner, patientId, caregiver, caregiverId) = await CareTeamAsync(Role.Caregiver);
        var created = await SeriesAsync(owner, patientId, caregiverId);

        await DeclineAsync(caregiver, patientId, created[1]!, "following");
        _clock.Now = _clock.Now.AddDays(1);
        await RunJobsAsync();

        Assert.Equal(1, await CountShiftsAsync(patientId));
    }

    [Fact]
    public async Task Confirmar_enquanto_o_responsavel_edita_da_conflito()
    {
        var (owner, patientId, caregiver, caregiverId) = await CareTeamAsync(Role.Caregiver);
        var shift = await ScheduleAsync(owner, patientId, NewShift(caregiverId, Local(3, 8), Local(3, 16)));
        var change = NewShift(caregiverId, Local(3, 9), Local(3, 17));
        change["version"] = shift["version"]!.DeepClone();
        await ReadAsync(await ConfirmAsync(caregiver, patientId, shift));

        var response = await PutShiftAsync(owner, patientId, shift, change);

        var problem = await AssertErrorAsync(response, HttpStatusCode.Conflict, "conflict");
        Assert.Equal("scheduled", problem.GetProperty("current").GetProperty("status").GetString());
    }

    [Theory]
    [InlineData("remove")]
    [InlineData("leave")]
    [InlineData("roles")]
    public async Task C1_7_Quem_deixa_de_cuidar_deixa_vagos(string way)
    {
        var (owner, patientId, caregiver, caregiverId) = await CareTeamAsync(Role.Caregiver);
        await ScheduleAsync(owner, patientId, NewShift(caregiverId, Local(3, 8), Local(3, 16)));
        await SeriesAsync(owner, patientId, caregiverId, firstDay: 4);
        await ReadAsync(await VolunteerAsync(caregiver, patientId, NewRequest(Local(3, 16), Local(3, 20))));

        var response = way switch
        {
            "remove" => await owner.DeleteAsync(Route(patientId, $"members/{caregiverId}"), Cancellation),
            "leave" => await caregiver.PostAsync(Route(patientId, "leave"), null, Cancellation),
            _ => await owner.PutAsJsonAsync(
                Route(patientId, $"members/{caregiverId}/roles"), new { roles = new[] { "family" } }, Cancellation),
        };
        _clock.Now = _clock.Now.AddDays(1);
        await RunJobsAsync();

        Assert.True(response.IsSuccessStatusCode);
        if (way != "leave")
        {
            var vacated = (await ReadAsync(response))["vacatedShifts"]!.AsArray();
            Assert.Equal("qui 3 jan, 08:00–16:00", Text(vacated[0]!, "label"));
        }

        Assert.Equal(0, await CountShiftsAsync(patientId));
        var (responsible, _) = await AddNewMemberAsync(patientId, Role.Responsible);
        Assert.Empty((await GetAsync(responsible, MyRequests)).AsArray());
    }

    [Fact]
    public async Task C10_Sincronizacao_traz_o_turno_cancelado()
    {
        var (owner, patientId, caregiver, caregiverId) = await CareTeamAsync(Role.Caregiver);
        var shift = await ScheduleAsync(owner, patientId, NewShift(caregiverId, Local(3, 8), Local(3, 16)));
        var cursor = (await GetAsync(caregiver, Changes(patientId)))["cursor"]!.GetValue<string>();
        _clock.Now = _clock.Now.AddMinutes(5);

        await DeleteShiftAsync(owner, patientId, shift);
        var changes = await GetAsync(caregiver, Changes(patientId, cursor));

        var changed = Assert.Single(changes["shifts"]!.AsArray())!;
        Assert.Equal("canceled", Text(changed, "status"));
    }

    private const string Daily = """{"kind":"daily"}""";

    private static DateTimeOffset Local(int day, int hour) => new(2030, 1, day, hour, 0, 0, TimeSpan.FromHours(-3));

    private static JsonNode Reference(Guid id) => new JsonObject { ["id"] = id };

    private static DateTimeOffset Instant(JsonNode node, string field) => node[field]!.GetValue<DateTimeOffset>();

    private static JsonObject NewShift(
        Guid caregiverId, DateTimeOffset start, DateTimeOffset end, string repeat = """{"kind":"none"}""") => new()
        {
            ["caregiverId"] = caregiverId,
            ["start"] = start,
            ["end"] = end,
            ["repeat"] = JsonNode.Parse(repeat),
        };

    private static JsonObject AnyShift() => NewShift(Guid.NewGuid(), Local(3, 8), Local(3, 16));

    private async Task<(HttpClient Client, Guid UserId)> AddNewMemberAsync(Guid patientId, Role role)
    {
        var (client, userId) = await SignUpAsync();
        await AddMemberAsync(userId, patientId, role);
        return (client, userId);
    }

    private static Task<HttpResponseMessage> PostShiftAsync(HttpClient client, Guid patientId, JsonObject shift) =>
        client.PostAsJsonAsync(Route(patientId, "shifts"), shift, Cancellation);

    private static async Task<JsonNode> ScheduleAsync(HttpClient client, Guid patientId, JsonObject shift) =>
        (await ReadAsync(await PostShiftAsync(client, patientId, shift)))[0]!;

    /// <summary>Todo dia das 08:00 às 16:00, a partir de 2/1.</summary>
    private static async Task<JsonArray> SeriesAsync(
        HttpClient client, Guid patientId, Guid caregiverId, int firstDay = 2) =>
        (await ReadAsync(await PostShiftAsync(
            client, patientId, NewShift(caregiverId, Local(firstDay, 8), Local(firstDay, 16), Daily)))).AsArray();

    private static Task<HttpResponseMessage> PutShiftAsync(
        HttpClient client, Guid patientId, JsonNode shift, JsonObject change, string scope = "this") =>
        client.PutAsJsonAsync(Route(patientId, $"shifts/{Id(shift)}?scope={scope}"), change, Cancellation);

    private static Task<HttpResponseMessage> DeleteShiftAsync(
        HttpClient client, Guid patientId, JsonNode shift, string scope = "this") =>
        client.DeleteAsync(Route(patientId, $"shifts/{Id(shift)}?scope={scope}"), Cancellation);

    private static Task<HttpResponseMessage> ConfirmAsync(HttpClient client, Guid patientId, JsonNode shift) =>
        client.PostAsync(Route(patientId, $"shifts/{Id(shift)}/confirm"), null, Cancellation);

    private static Task<HttpResponseMessage> DeclineAsync(
        HttpClient client, Guid patientId, JsonNode shift, string scope = "this") =>
        client.PostAsJsonAsync(
            Route(patientId, $"shifts/{Id(shift)}/decline?scope={scope}"), new { note = "Não vou." }, Cancellation);

    private static Task<JsonNode> GetScheduleAsync(HttpClient client, Guid patientId, int fromDay, int toDay) =>
        GetAsync(client, Route(patientId, $"schedule?from=2030-01-{fromDay:00}&to=2030-01-{toDay:00}"));

    /// <summary>Os turnos que continuam valendo.</summary>
    private async Task<int> CountShiftsAsync(Guid patientId)
    {
        var count = 0;
        await UsingDatabaseAsync(async database => count = await database.Shifts.CountAsync(
            shift => shift.PatientId == patientId && shift.CanceledAt == null, Cancellation));
        return count;
    }

    private ShiftRequest PendingRequest(Guid patientId, Guid userId) => new()
    {
        Id = Guid.CreateVersion7(),
        PatientId = patientId,
        UserId = userId,
        Start = _clock.Now.AddDays(3),
        End = _clock.Now.AddDays(3).AddHours(8),
        CreatedAt = _clock.Now,
        ExpiresAt = _clock.Now.AddDays(30),
    };

    private ShiftSeries DailySeries(Guid patientId, Guid userId) => new()
    {
        PatientId = patientId,
        CaregiverUserId = userId,
        FirstDate = new(2030, 1, 3),
        StartTime = new(8, 0),
        DurationMinutes = 60,
        Repeat = new DailyRepeat(),
        CreatedByUserId = userId,
        CreatedAt = _clock.Now,
        Until = new(2030, 1, 3),
        GeneratedThrough = new(2030, 1, 3),
    };
}
