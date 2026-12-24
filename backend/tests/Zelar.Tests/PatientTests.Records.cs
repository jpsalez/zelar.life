using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using Zelar.Api.Common;
using Zelar.Api.Modules.Records;
using Zelar.Api.Modules.Team;

namespace Zelar.Tests;

public sealed partial class PatientTests
{
    [Fact]
    public async Task Membro_de_outro_paciente_recebe_404_nas_tarefas_e_nas_faixas()
    {
        var (owner, _) = await SignUpAsync();
        var patientId = await CreatePatientAsync(owner);
        var (other, _) = await SignUpAsync();
        await CreatePatientAsync(other);
        var (removed, removedId) = await SignUpAsync();
        await AddMemberAsync(removedId, patientId, Role.Caregiver, removedAt: _clock.Now);

        foreach (var client in new[] { other, removed })
        {
            foreach (var resource in new[] { "tasks?date=2030-01-01", "vitals-ranges" })
            {
                await AssertErrorAsync(
                    await client.GetAsync(Route(patientId, resource), Cancellation),
                    HttpStatusCode.NotFound, "not_found");
            }
        }
    }

    [Theory]
    [InlineData(Role.Caregiver)]
    [InlineData(Role.Family)]
    public async Task Todo_membro_le_as_tarefas_e_as_faixas(Role role)
    {
        var (owner, _) = await SignUpAsync();
        var patientId = await CreatePatientAsync(owner);
        var (client, userId) = await SignUpAsync();
        await AddMemberAsync(userId, patientId, role);

        Assert.Empty((await GetAsync(client, Route(patientId, "tasks?date=2030-01-01"))).AsArray());
        Assert.Equal(5, (await GetAsync(client, Route(patientId, "vitals-ranges"))).AsObject().Count);
    }

    [Theory]
    [InlineData("tasks")]
    [InlineData("tasks?date=ontem")]
    [InlineData("tasks?date=9999-12-31")]
    public async Task Data_ausente_ou_invalida_e_recusada(string resource)
    {
        var (owner, _) = await SignUpAsync();
        var patientId = await CreatePatientAsync(owner);

        await AssertErrorAsync(
            await owner.GetAsync(Route(patientId, resource), Cancellation), HttpStatusCode.BadRequest, "validation");
    }

    [Fact]
    public async Task Tarefas_do_dia_juntam_plano_e_registros_no_fuso_do_paciente()
    {
        var (owner, ownerId) = await SignUpAsync();
        var patientId = await CreatePatientAsync(owner);
        await UsingDatabaseAsync(database => database.Patients
            .Where(patient => patient.Id == patientId)
            .ExecuteUpdateAsync(set => set.SetProperty(patient => patient.TimeZone, "Asia/Tokyo"), Cancellation));
        var medication = (await AddItemAsync(owner, patientId, "medications", NewMedication()))["id"]!
            .GetValue<Guid>();
        var asNeeded = NewMedication("Dipirona", "500 mg");
        asNeeded["schedule"] = JsonNode.Parse(
            """{"kind": "as_needed", "reason": "Dor", "minIntervalHours": 6, "maxPerDay": 4}""");
        var asNeededId = (await AddItemAsync(owner, patientId, "medications", asNeeded))["id"]!.GetValue<Guid>();
        // O relógio está em 2030-01-02 02:00 UTC: 11:00 do dia 2 em Tóquio.
        var date = new DateOnly(2030, 1, 2);
        await AddRecordAsync(patientId, ownerId, medication, date, new TimeOnly(20, 0), _clock.Now);
        await AddRecordAsync(patientId, ownerId, asNeededId, date.AddDays(-1), null, _clock.Now.AddHours(-20));

        var tasks = (await GetAsync(owner, Route(patientId, "tasks?date=2030-01-02"))).AsArray();

        // Os itens começaram às 11:00: a dose das 08:00 já tinha passado.
        Assert.Equal(2, tasks.Count);
        var dose = tasks[0]!;
        Assert.Equal($"{medication}|2030-01-02|20:00", dose["id"]!.GetValue<string>());
        Assert.Equal("medication", dose["kind"]!.GetValue<string>());
        Assert.Equal("medication", dose["recordType"]!.GetValue<string>());
        Assert.Equal("done", dose["status"]!.GetValue<string>());
        Assert.False(dose["late"]!.GetValue<bool>());
        Assert.Equal(60, dose["lateToleranceMinutes"]!.GetValue<int>());
        Assert.Equal("Carla", dose["record"]!["by"]!["name"]!.GetValue<string>());
        Assert.Equal("form", dose["record"]!["by"]!["via"]!.GetValue<string>());
        Assert.Equal(dose["id"]!.GetValue<string>(), dose["record"]!["taskId"]!.GetValue<string>());
        Assert.Equal("medication", dose["record"]!["data"]!["type"]!.GetValue<string>());
        Assert.Empty(dose["otherRecords"]!.AsArray());
        var needed = tasks[1]!;
        Assert.Equal("asNeeded", needed["kind"]!.GetValue<string>());
        Assert.Null(needed["time"]);
        Assert.Equal(1, needed["asNeeded"]!["takenLast24h"]!.GetValue<int>());
        Assert.Equal(_clock.Now.AddHours(-14), needed["asNeeded"]!["availableFrom"]!.GetValue<DateTimeOffset>());
    }

    [Fact]
    public async Task Faixas_criticas_vem_da_rotina_de_sinais_e_o_resto_do_padrao()
    {
        var (owner, _) = await SignUpAsync();
        var patientId = await CreatePatientAsync(owner);
        var routine = NewRoutine("vitals");
        routine["vitals"] = JsonNode.Parse("""
            {"measure": ["pressure", "glucose"],
             "critical": {"pressure": {"max": 160, "diastolic": 100}, "glucose": {"min": 70}}}
            """);
        await AddItemAsync(owner, patientId, "routines", routine);

        var ranges = await GetAsync(owner, Route(patientId, "vitals-ranges"));

        Assert.True(JsonNode.DeepEquals(
            JsonNode.Parse("""
                {
                  "systolic": {"normal": [90, 139], "critical": [null, 160]},
                  "diastolic": {"normal": [60, 89], "critical": [null, 100]},
                  "glucose": {"normal": [70, 140], "critical": [70, 300]},
                  "temperature": {"normal": [36, 37.5]},
                  "saturation": {"normal": [94, 100], "critical": [90, null]}
                }
                """),
            ranges), ranges.ToJsonString());
    }

    [Fact]
    public async Task C3_10_Banco_aceita_um_so_registro_principal_por_dose()
    {
        var (owner, ownerId) = await SignUpAsync();
        var patientId = await CreatePatientAsync(owner);
        var itemId = (await AddItemAsync(owner, patientId, "medications", NewMedication()))["id"]!.GetValue<Guid>();
        var date = new DateOnly(2030, 1, 1);
        Task AddAsync(bool duplicate = false) => AddRecordAsync(
            patientId, ownerId, itemId, date, new TimeOnly(8, 0), _clock.Now, duplicate);

        await AddAsync();
        await AddAsync(duplicate: true);

        await Assert.ThrowsAsync<DbUpdateException>(() => AddAsync());
    }

    private Task AddRecordAsync(
        Guid patientId, Guid authorId, Guid? planItemId, DateOnly date, TimeOnly? time, DateTimeOffset at,
        bool duplicate = false) =>
        UsingDatabaseAsync(async database =>
        {
            database.Add(new CareRecord
            {
                Id = Guid.CreateVersion7(),
                PatientId = patientId,
                AuthorUserId = authorId,
                PlanItemId = planItemId,
                ScheduledDate = date,
                ScheduledTime = time,
                Type = RecordType.Medication,
                Title = "Losartana 50 mg",
                Status = RecordStatus.Done,
                Data = """{"type": "medication", "dose": "50 mg"}""",
                At = at,
                CreatedAt = at,
                ReceivedAt = at,
                UpdatedAt = at,
                Via = AuditVia.Form,
                IsDuplicate = duplicate,
            });
            await database.SaveChangesAsync(Cancellation);
        });
}
