using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using Zelar.Api.Common;
using Zelar.Api.Data.Migrations;
using Zelar.Api.Modules.Handoff;
using Zelar.Api.Modules.Records;
using Zelar.Api.Modules.Team;

namespace Zelar.Tests;

/// <summary>Todo familiar é cuidador e a tarefa de um dia só. O relógio começa em 1/1/2030 às 23:00.</summary>
public sealed partial class PatientTests
{
    [Fact]
    public async Task Familiar_e_responsavel_sempre_ficam_como_cuidadores()
    {
        var (owner, _) = await SignUpAsync();
        var patientId = await CreatePatientAsync(owner);
        var creator = Assert.Single((await GetAsync(owner, Route(patientId, "members"))).AsArray())!;
        Assert.Equal("""["responsible","caregiver","family"]""", creator["roles"]!.ToJsonString());

        var invitation = await ReadAsync(await owner.PostAsJsonAsync(
            Route(patientId, "invitations"),
            new { name = "Pedro", relation = "Neto", contact = "pedro@exemplo.com", roles = new[] { "family" } },
            Cancellation));
        Assert.Equal("""["caregiver","family"]""", invitation["roles"]!.ToJsonString());

        var (_, memberId) = await AddNewMemberAsync(patientId, Role.Caregiver);
        Assert.True((await ChangeRolesAsync(owner, patientId, memberId, "responsible")).IsSuccessStatusCode);
        var member = (await GetAsync(owner, Route(patientId, "members"))).AsArray()
            .Single(entry => entry!["id"]!.GetValue<Guid>() == memberId)!;
        Assert.Equal("""["responsible","caregiver"]""", member["roles"]!.ToJsonString());
    }

    [Theory]
    [InlineData("Responsible", "Responsible,Caregiver,Family")]
    [InlineData("Family", "Caregiver,Family")]
    [InlineData("Responsible,Family", "Responsible,Caregiver,Family")]
    [InlineData("Responsible,Caregiver", "Responsible,Caregiver")]
    [InlineData("Caregiver", "Caregiver")]
    public async Task Migracao_completa_os_papeis(string before, string after)
    {
        var (owner, _) = await SignUpAsync();
        var patientId = await CreatePatientAsync(owner);
        var (_, userId) = await AddNewMemberAsync(patientId, Role.Caregiver);
        await ChangeMembershipAsync(
            userId, membership => membership.Roles = [.. before.Split(',').Select(Enum.Parse<Role>)]);

        await UsingDatabaseAsync(async database =>
        {
            await database.Database.ExecuteSqlRawAsync(_20261227050015_FamilyCaresToo.Sql, Cancellation);
            var membership = await database.Memberships.SingleAsync(
                entity => entity.PatientId == patientId && entity.UserId == userId, Cancellation);
            Assert.Equal(after, string.Join(',', membership.Roles));
        });
    }

    [Fact]
    public async Task Tarefa_de_um_dia_so_vale_no_dia_sem_avisar_mudanca_do_plano()
    {
        var team = await TeamAsync();

        await AddItemAsync(team.Caregiver, team.PatientId, "routines", OnceRoutine("2030-01-01"));
        await RunJobsAsync();

        var task = Assert.Single(
            (await GetAsync(team.Owner, Route(team.PatientId, "tasks?date=2030-01-01"))).AsArray())!;
        Assert.Equal(("08:00", "pending"), (Text(task, "time"), Text(task, "status")));
        Assert.Empty((await GetAsync(team.Owner, Route(team.PatientId, "tasks?date=2030-01-02"))).AsArray());
        // Nem mudança do plano, nem atraso de uma tarefa que já nasceu fora do prazo.
        foreach (var client in new[] { team.Owner, team.Caregiver })
        {
            var kinds = await NoticeKindsAsync(client);
            Assert.DoesNotContain("plan_changed", kinds);
            Assert.DoesNotContain("late_routine", kinds);
        }
        Assert.Single((await GetAsync(team.Owner, Route(team.PatientId, "plan")))["routines"]!.AsArray());

        await AdvanceToAsync(Local(2, 9));

        Assert.Empty((await GetAsync(team.Owner, Route(team.PatientId, "plan")))["routines"]!.AsArray());
        Assert.Single((await GetAsync(team.Owner, Route(team.PatientId, "tasks?date=2030-01-01"))).AsArray());
    }

    [Fact]
    public async Task Tarefa_de_um_dia_so_e_de_quem_criou_ou_do_responsavel()
    {
        var team = await TeamAsync();
        var path = team.PatientId;
        var item = await AddItemAsync(team.Caregiver, path, "routines", OnceRoutine("2030-01-03"));

        foreach (var response in new[]
        {
            await PutItemAsync(team.Family, path, "routines", item, OnceRoutine("2030-01-04")),
            await DeleteItemAsync(team.Family, path, "routines", item),
            await PutItemAsync(team.Caregiver, path, "routines", item, NewRoutine("bath")),
            await SuspendAsync(team.Caregiver, path, "routines", item, "Pausa"),
            await PostItemAsync(team.Caregiver, path, "routines", NewRoutine("bath")),
        })
        {
            await AssertErrorAsync(response, HttpStatusCode.Forbidden, "forbidden");
        }

        await AssertErrorAsync(
            await PutItemAsync(team.Owner, path, "routines", item, NewRoutine("bath")),
            HttpStatusCode.BadRequest, "validation");
        await AssertErrorAsync(
            await PostItemAsync(team.Owner, path, "routines", OnceRoutine("2029-12-31")),
            HttpStatusCode.BadRequest, "validation");
        var medication = NewMedication();
        medication["days"] = new JsonObject { ["kind"] = "once", ["date"] = "2030-01-03" };
        Assert.Equal(
            HttpStatusCode.BadRequest,
            (await PostItemAsync(team.Owner, path, "medications", medication)).StatusCode);

        item = await ReadAsync(await PutItemAsync(team.Caregiver, path, "routines", item, OnceRoutine("2030-01-04")));
        item = await ReadAsync(await PutItemAsync(team.Owner, path, "routines", item, OnceRoutine("2030-01-05")));
        // Sem o prazo de 24 h: o dia dela ainda não chegou.
        await AdvanceToAsync(Local(3, 10));
        Assert.Equal(
            HttpStatusCode.NoContent,
            (await DeleteItemAsync(team.Caregiver, path, "routines", item)).StatusCode);
    }

    [Fact]
    public async Task Cuidador_desfaz_a_tarefa_que_criou_e_outro_cuidador_nao()
    {
        var team = await TeamAsync();
        var (other, _) = await AddNewMemberAsync(team.PatientId, Role.Caregiver);
        var item = await AddItemAsync(team.Caregiver, team.PatientId, "routines", OnceRoutine("2030-01-01"));

        async Task<bool> CanEditAsync(HttpClient client) => Assert.Single(
            (await GetAsync(client, Route(team.PatientId, "plan")))["routines"]!.AsArray())!["canEdit"]!
            .GetValue<bool>();
        Assert.True(await CanEditAsync(team.Caregiver));
        Assert.True(await CanEditAsync(team.Owner));
        Assert.False(await CanEditAsync(other));

        await AssertErrorAsync(
            await DeleteItemAsync(other, team.PatientId, "routines", item), HttpStatusCode.Forbidden, "forbidden");
        Assert.Equal(
            HttpStatusCode.NoContent,
            (await DeleteItemAsync(team.Caregiver, team.PatientId, "routines", item)).StatusCode);
        Assert.Empty(
            (await GetAsync(team.Owner, Route(team.PatientId, "tasks?date=2030-01-01"))).AsArray());
    }

    [Fact]
    public async Task Tarefa_de_um_dia_so_nao_define_limite_critico()
    {
        var team = await TeamAsync();
        var ranges = await GetAsync(team.Owner, Route(team.PatientId, "vitals-ranges"));
        var routine = NewRoutine("vitals");
        routine["recurrence"] = OnceRoutine("2030-01-01")["recurrence"]!.DeepClone();
        routine["vitals"]!["critical"]!["pressure"]!["max"] = 250;

        await AddItemAsync(team.Caregiver, team.PatientId, "routines", routine);

        Assert.True(JsonNode.DeepEquals(
            ranges, await GetAsync(team.Owner, Route(team.PatientId, "vitals-ranges"))));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Vago_so_avisa_quem_precisa(bool hasProfessional)
    {
        var (owner, _) = await SignUpAsync();
        var patientId = await CreatePatientAsync(owner);
        await RunJobsAtAsync(Local(2, 17));
        // Uma pessoa só não tem a quem pedir.
        Assert.Empty(await KindsOfAsync(owner, "shift_vacant"));

        var (other, _) = await AddNewMemberAsync(patientId, hasProfessional ? Role.Caregiver : Role.Family);
        await RunJobsAsync();

        var (notified, quiet) = hasProfessional ? (other, owner) : (owner, other);
        Assert.NotEmpty(await KindsOfAsync(notified, "shift_vacant"));
        Assert.Empty(await KindsOfAsync(quiet, "shift_vacant"));
    }

    [Theory]
    [InlineData(Role.Caregiver, true)]
    [InlineData(Role.Family, false)]
    public async Task Aviso_de_jornada_so_para_profissional(Role role, bool warned)
    {
        var (owner, _) = await SignUpAsync();
        var patientId = await CreatePatientAsync(owner);
        var (_, memberId) = await AddNewMemberAsync(patientId, role);
        await ScheduleAsync(owner, patientId, NewShift(memberId, Local(3, 8), Local(3, 20)));

        var warnings = await ReadAsync(await owner.PostAsJsonAsync(
            Route(patientId, "shifts/check"), NewShift(memberId, Local(3, 22), Local(4, 6)), Cancellation));

        Assert.Equal(warned, warnings.ToJsonString().Contains("short_rest"));
    }

    [Fact]
    public void Resumo_cita_o_atraso_do_que_foi_feito()
    {
        var at = Local(1, 8).ToUniversalTime();
        var record = new CareRecord
        {
            Id = Guid.CreateVersion7(),
            PatientId = Guid.Empty,
            AuthorUserId = Guid.Empty,
            Type = RecordType.Bath,
            Title = "Banho",
            Status = RecordStatus.Done,
            Reason = "Estava dormindo",
            Note = $"{new string('a', 299)}😀 fim",
            Data = """{"type": "bath"}""",
            At = at,
            CreatedAt = at,
            ReceivedAt = at,
            UpdatedAt = at,
            Via = AuditVia.Form,
        };

        var summary = HandoffSummary.Write(
            new([record], 1, 1, new Dictionary<string, VitalsRange>(), "America/Sao_Paulo"), []);

        Assert.Contains("08:00 Banho: feito com atraso. Motivo: Estava dormindo", summary);
        // A observação longa é cortada, sem partir o emoji.
        Assert.Contains($"08:00 Banho: observação: {new string('a', 299)}…", summary);
    }

    private static JsonObject OnceRoutine(string date)
    {
        var routine = NewRoutine("other");
        routine["recurrence"] = new JsonObject { ["kind"] = "once", ["date"] = date };
        return routine;
    }
}
