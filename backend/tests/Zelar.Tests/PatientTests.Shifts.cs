using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using Zelar.Api.Common;
using Zelar.Api.Modules.Shifts;
using Zelar.Api.Modules.Team;

namespace Zelar.Tests;

public sealed partial class PatientTests
{
    [Theory]
    [InlineData(Role.Responsible)]
    [InlineData(Role.Caregiver)]
    [InlineData(Role.Family)]
    public async Task C5_1_Familiar_inicia_turno(Role role)
    {
        var (_, patientId, member, memberId) = await CareTeamAsync(role);

        var response = await StartShiftAsync(member, patientId, NewStart());
        var shift = await ReadAsync(response);
        var active = await GetAsync(member, ActiveShift);
        var ended = (await ReadAsync(await EndShiftAsync(member, patientId, shift, NewEnd())))["shift"]!;

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.Equal("in_progress", Text(shift, "status"));
        Assert.Equal(memberId, Id(shift["caregiver"]!));
        Assert.Equal(Id(shift), Id(active));
        Assert.Equal("done", Text(ended, "status"));
        var none = await member.GetAsync(ActiveShift, Cancellation);
        Assert.Equal(HttpStatusCode.NoContent, none.StatusCode);
    }

    [Theory]
    [InlineData(30, true)]
    [InlineData(31, false)]
    public async Task C5_2_Ate_30_min_antes_usa_o_escalado(int minutesBefore, bool scheduled)
    {
        var (_, patientId, caregiver, caregiverId) = await CareTeamAsync(Role.Caregiver);
        var shiftId = await ScheduleShiftAsync(patientId, caregiverId, _clock.Now.AddMinutes(minutesBefore));

        var shift = await ReadAsync(await StartShiftAsync(caregiver, patientId, NewStart()));

        Assert.Equal(scheduled, Id(shift) == shiftId);
        Assert.Equal(!scheduled, shift["unscheduled"]!.GetValue<bool>());
        await UsingDatabaseAsync(async database => Assert.Equal(
            scheduled,
            (await database.Shifts.SingleAsync(entity => entity.Id == shiftId, Cancellation)).ConfirmedAt is not null));
    }

    [Theory]
    [InlineData(Role.Caregiver, true)]
    [InlineData(Role.Family, false)]
    [InlineData(Role.Responsible, false)]
    public async Task C5_2_Fora_da_escala_avisa_so_se_cuidador(Role role, bool notified)
    {
        var (owner, patientId, member, _) = await CareTeamAsync(role);

        var shift = await ReadAsync(await StartShiftAsync(member, patientId, NewStart()));

        Assert.True(shift["unscheduled"]!.GetValue<bool>());
        Assert.Null(shift["end"]);
        Assert.Equal(notified ? ["shift_off_schedule"] : [], await NoticeKindsAsync(owner));
        // 23h em São Paulo, já no dia seguinte em UTC.
        await UsingDatabaseAsync(async database => Assert.Equal(
            new DateOnly(2030, 1, 1),
            (await database.Shifts.SingleAsync(entity => entity.Id == Id(shift), Cancellation)).LocalDate));
    }

    [Fact]
    public async Task C5_3_Um_turno_por_vez_entre_pacientes()
    {
        var (owner, _) = await SignUpAsync();
        var patientId = await CreatePatientAsync(owner);
        var otherPatientId = await CreatePatientAsync(owner);

        var responses = await Task.WhenAll(
            StartShiftAsync(owner, patientId, NewStart()), StartShiftAsync(owner, otherPatientId, NewStart()));
        var again = await StartShiftAsync(owner, patientId, NewStart());

        var refused = Assert.Single(responses, response => response.StatusCode != HttpStatusCode.Created);
        await AssertErrorAsync(refused, HttpStatusCode.Conflict, "shift_already_active");
        await AssertErrorAsync(again, HttpStatusCode.Conflict, "shift_already_active");
    }

    [Fact]
    public async Task C5_3_Inicio_simultaneo_que_so_o_banco_ve_e_recusado()
    {
        var (owner, ownerId) = await SignUpAsync();
        var patientId = await CreatePatientAsync(owner);
        var otherPatientId = await CreatePatientAsync(owner);
        Task<HttpResponseMessage> sent = null!;

        await UsingDatabaseAsync(async database =>
        {
            await using var transaction = await database.Database.BeginTransactionAsync(Cancellation);
            database.Add(ScheduledShift(otherPatientId, ownerId, _clock.Now, startedAt: _clock.Now));
            await database.SaveChangesAsync(Cancellation);
            sent = StartShiftAsync(owner, patientId, NewStart());
            await WaitForBlockedInsertAsync(sent);
            await transaction.CommitAsync(Cancellation);
        });

        await AssertErrorAsync(await sent, HttpStatusCode.Conflict, "shift_already_active");
    }

    [Fact]
    public async Task C5_3_Encerra_2h_apos_o_previsto()
    {
        var (_, patientId, caregiver, caregiverId) = await CareTeamAsync(Role.Caregiver);
        var shiftId = await ScheduleShiftAsync(patientId, caregiverId, _clock.Now);
        await ReadAsync(await StartShiftAsync(caregiver, patientId, NewStart()));
        var limit = _clock.Now.AddHours(8 + 2);

        await AssertClosedAtLimitAsync(shiftId, limit);
    }

    [Fact]
    public async Task C5_3_Sem_previsto_encerra_em_12h()
    {
        var (owner, _) = await SignUpAsync();
        var patientId = await CreatePatientAsync(owner);
        var shift = await ReadAsync(await StartShiftAsync(owner, patientId, NewStart()));

        await AssertClosedAtLimitAsync(Id(shift), _clock.Now.AddHours(12));
    }

    [Fact]
    public async Task C5_1_Familiar_nao_encerra_o_turno_de_outro()
    {
        var (owner, patientId, caregiver, _) = await CareTeamAsync(Role.Caregiver);
        var (family, familyId) = await SignUpAsync();
        await AddMemberAsync(familyId, patientId, Role.Family);
        var shift = await ReadAsync(await StartShiftAsync(caregiver, patientId, NewStart()));

        var refused = await EndShiftAsync(family, patientId, shift, NewEnd());
        var byResponsible = await EndShiftAsync(owner, patientId, shift, NewEnd());
        _clock.Now = _clock.Now.AddMinutes(1);
        var late = await EndShiftAsync(caregiver, patientId, shift, NewEnd());

        await AssertErrorAsync(refused, HttpStatusCode.Forbidden, "forbidden");
        Assert.Equal(HttpStatusCode.OK, byResponsible.StatusCode);
        await AssertErrorAsync(late, HttpStatusCode.Conflict, "shift_not_active");
    }

    [Fact]
    public async Task C5_3_Dono_e_responsavel_encerram_ao_mesmo_tempo()
    {
        var (owner, patientId, caregiver, _) = await CareTeamAsync(Role.Caregiver);
        var shift = await ReadAsync(await StartShiftAsync(caregiver, patientId, NewStart()));
        var byOwner = NewEnd();
        byOwner["createdAt"] = _clock.Now.AddSeconds(1);

        var responses = await RaceAsync(
            patientId, () => EndShiftAsync(caregiver, patientId, shift, NewEnd()),
            () => EndShiftAsync(owner, patientId, shift, byOwner));

        var refused = Assert.Single(responses, response => response.StatusCode != HttpStatusCode.OK);
        await AssertErrorAsync(refused, HttpStatusCode.Conflict, "shift_not_active");
    }

    [Fact]
    public async Task Turno_de_quem_nao_e_membro_responde_404()
    {
        var (owner, _) = await SignUpAsync();
        var patientId = await CreatePatientAsync(owner);
        var shift = await ReadAsync(await StartShiftAsync(owner, patientId, NewStart()));
        var (stranger, _) = await SignUpAsync();

        await AssertErrorAsync(
            await StartShiftAsync(stranger, patientId, NewStart()), HttpStatusCode.NotFound, "not_found");
        await AssertErrorAsync(
            await EndShiftAsync(stranger, patientId, shift, NewEnd()), HttpStatusCode.NotFound, "not_found");
    }

    [Fact]
    public async Task Horas_de_turno_invalidas_sao_recusadas()
    {
        var (owner, _) = await SignUpAsync();
        var patientId = await CreatePatientAsync(owner);
        var future = NewStart();
        future["startedAt"] = _clock.Now.AddMinutes(1);

        var refused = await StartShiftAsync(owner, patientId, future);
        var shift = await ReadAsync(await StartShiftAsync(owner, patientId, NewStart()));
        var end = NewEnd();
        end["endedAt"] = _clock.Now.AddMinutes(-1);
        var early = await EndShiftAsync(owner, patientId, shift, end);

        await AssertErrorAsync(refused, HttpStatusCode.Conflict, "future_time");
        await AssertErrorAsync(early, HttpStatusCode.BadRequest, "validation");
    }

    private const string ActiveShift = "/api/v1/me/shifts/active";

    private async Task<(HttpClient Owner, Guid PatientId, HttpClient Member, Guid MemberId)> CareTeamAsync(Role role)
    {
        var (owner, ownerId) = await SignUpAsync();
        var patientId = await CreatePatientAsync(owner);
        if (role == Role.Responsible)
        {
            return (owner, patientId, owner, ownerId);
        }

        var (member, memberId) = await SignUpAsync();
        await AddMemberAsync(memberId, patientId, role);
        return (owner, patientId, member, memberId);
    }

    private JsonObject NewStart() =>
        new() { ["id"] = Guid.CreateVersion7(), ["startedAt"] = _clock.Now, ["createdAt"] = _clock.Now };

    private JsonObject NewEnd() => new() { ["endedAt"] = _clock.Now, ["createdAt"] = _clock.Now };

    private static Task<HttpResponseMessage> StartShiftAsync(HttpClient client, Guid patientId, JsonObject start) =>
        client.PostAsJsonAsync(Route(patientId, "shifts/start"), start, Cancellation);

    private static Task<HttpResponseMessage> EndShiftAsync(
        HttpClient client, Guid patientId, JsonNode shift, JsonObject end) =>
        client.PostAsJsonAsync(Route(patientId, $"shifts/{Id(shift)}/end"), end, Cancellation);

    private static JsonObject ShiftItem(Guid patientId, JsonObject payload, string operation = "create")
    {
        var item = Item(patientId, payload, operation);
        item["kind"] = "shift";
        return item;
    }

    private static Shift ScheduledShift(
        Guid patientId, Guid userId, DateTimeOffset plannedStart, DateTimeOffset? startedAt = null) => new()
        {
            Id = Guid.CreateVersion7(),
            PatientId = patientId,
            UserId = userId,
            LocalDate = PatientTime.ToDate(plannedStart, "America/Sao_Paulo"),
            PlannedStart = plannedStart,
            PlannedEnd = plannedStart.AddHours(8),
            StartedAt = startedAt,
            UpdatedAt = plannedStart,
        };

    private async Task<Guid> ScheduleShiftAsync(Guid patientId, Guid userId, DateTimeOffset plannedStart)
    {
        var shift = ScheduledShift(patientId, userId, plannedStart);
        await UsingDatabaseAsync(async database =>
        {
            database.Add(shift);
            await database.SaveChangesAsync(Cancellation);
        });
        return shift.Id;
    }

    /// <summary>Um minuto antes segue aberto; no limite encerra, e a segunda rodada não repete.</summary>
    private async Task AssertClosedAtLimitAsync(Guid shiftId, DateTimeOffset limit)
    {
        _clock.Now = limit.AddMinutes(-1);
        await RunJobsAsync();
        await UsingDatabaseAsync(async database => Assert.Null(
            (await database.Shifts.SingleAsync(entity => entity.Id == shiftId, Cancellation)).EndedAt));

        _clock.Now = limit;
        await RunJobsAsync();
        await RunJobsAsync();

        await UsingDatabaseAsync(async database =>
        {
            var shift = await database.Shifts.SingleAsync(entity => entity.Id == shiftId, Cancellation);
            Assert.Equal(limit, shift.EndedAt);
            Assert.True(shift.AutoClosed);
            var audit = await database.AuditEntries.SingleAsync(
                entry => entry.EntityId == shiftId && entry.Action == "end", Cancellation);
            Assert.Equal(AuditVia.System, audit.Via);
        });
    }

    private Task WaitForBlockedInsertAsync(Task request) => UsingDatabaseAsync(async database =>
    {
        while (!request.IsCompleted && !await database.Database
            .SqlQuery<bool>($"""
                SELECT EXISTS (
                    SELECT 1 FROM pg_stat_activity
                    WHERE datname = current_database() AND wait_event_type = 'Lock' AND query LIKE 'INSERT%'
                ) AS "Value"
                """)
            .SingleAsync(Cancellation))
        {
            await Task.Yield();
        }
    });
}
