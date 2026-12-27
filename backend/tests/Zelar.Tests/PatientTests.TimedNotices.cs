using System.Net.Http.Json;
using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using Zelar.Api.Modules.Auth;
using Zelar.Api.Modules.Team;

namespace Zelar.Tests;

/// <summary>
/// Os avisos por horário das doses e do resumo. O relógio começa em 1/1/2030 às 23:00 de São Paulo; a Losartana
/// cadastrada então tem doses às 08:00 e às 20:00.
/// </summary>
public sealed partial class PatientTests
{
    [Fact]
    public async Task C6_Job_duas_vezes_nao_repete()
    {
        var team = await TeamAsync();
        await AddItemAsync(team.Owner, team.PatientId, "medications", NewMedication());

        await RunJobsAtAsync(Local(2, 8));
        await RunJobsAsync();

        Assert.Single(await KindsOfAsync(team.Caregiver, "dose_reminder"));
        Assert.Empty(await KindsOfAsync(team.Owner, "dose_reminder"));
        Assert.Empty(await KindsOfAsync(team.Family, "dose_reminder"));
    }

    [Theory]
    [InlineData("on_shift")]
    [InlineData("off_shift")]
    [InlineData("no_caregiver")]
    public async Task C6_Lembrete_vai_a_quem_esta_de_plantao(string situation)
    {
        var team = await TeamAsync();
        var (other, _) = await AddNewMemberAsync(team.PatientId, Role.Caregiver);
        await AddItemAsync(team.Owner, team.PatientId, "medications", NewMedication());
        await AdvanceToAsync(Local(2, 8));
        if (situation == "on_shift")
        {
            await ReadAsync(await StartShiftAsync(other, team.PatientId, NewStart()));
        }
        else if (situation == "no_caregiver")
        {
            await UsingDatabaseAsync(database => database.Memberships
                .Where(member => member.PatientId == team.PatientId && !member.Roles.Contains(Role.Family))
                .ExecuteDeleteAsync(Cancellation));
        }

        await RunJobsAsync();

        var reminded = new List<bool>();
        foreach (var client in new[] { other, team.Caregiver, team.Owner })
        {
            reminded.Add((await KindsOfAsync(client, "dose_reminder")).Length == 1);
        }

        Assert.Equal(
            situation switch
            {
                "on_shift" => [true, false, false],
                "off_shift" => [true, true, false],
                _ => [false, false, true],
            },
            reminded);
    }

    [Fact]
    public async Task Dose_registrada_antes_nao_gera_aviso_e_desfeita_volta_a_ser_lembrada()
    {
        var team = await TeamAsync();
        var taskId = await EveningTaskAsync(team);
        await RunJobsAtAsync(Local(2, 20));
        await AdvanceToAsync(Local(2, 20).AddMinutes(5));
        var record = await ReadAsync(await PostRecordAsync(team.Caregiver, team.PatientId, NewDose(taskId)));
        await RunJobsAsync();
        Assert.Empty(await KindsOfAsync(team.Caregiver, "dose_reminder"));

        Assert.True((await UndoRecordAsync(team.Caregiver, team.PatientId, record, _clock.Now)).IsSuccessStatusCode);
        await RunJobsAsync();

        Assert.Single(await KindsOfAsync(team.Caregiver, "dose_reminder"));
    }

    [Fact]
    public async Task Falha_em_um_paciente_nao_para_os_avisos_dos_demais()
    {
        var broken = await TeamAsync();
        var team = await TeamAsync();
        await AddItemAsync(team.Owner, team.PatientId, "medications", NewMedication());
        await SetTimeZoneAsync(broken.PatientId, "Marte/Olimpo");

        await RunJobsAtAsync(Local(2, 8));

        Assert.Single(await KindsOfAsync(team.Caregiver, "dose_reminder"));
        // O banco é dos testes todos: o paciente quebrado não fica para os outros.
        await SetTimeZoneAsync(broken.PatientId, "America/Sao_Paulo");
    }

    [Fact]
    public async Task C2_4_Vigencia_nova_e_suspensao_nao_avisam_dose_antiga()
    {
        var team = await TeamAsync();
        await AdvanceToAsync(Local(2, 9));
        var item = await AddItemAsync(team.Owner, team.PatientId, "medications", NewMedication());
        await RunJobsAsync();
        Assert.Empty(await KindsOfAsync(team.Caregiver, "late_medication"));

        await RunJobsAtAsync(Local(2, 21));
        Assert.Single(await KindsOfAsync(team.Caregiver, "late_medication"));
        await ReadAsync(await SuspendAsync(team.Owner, team.PatientId, "medications", item, "Pausa"));
        await RunJobsAsync();

        Assert.Empty(await KindsOfAsync(team.Caregiver, "late_medication"));
    }

    [Theory]
    [InlineData("revoke")]
    [InlineData("delete")]
    public async Task Sem_consentimento_ou_em_exclusao_nada_e_avisado(string situation)
    {
        var team = await TeamAsync();
        await AddItemAsync(team.Owner, team.PatientId, "medications", NewMedication());
        await UsingDatabaseAsync(async database =>
        {
            if (situation == "delete")
            {
                (await database.Patients.SingleAsync(entity => entity.Id == team.PatientId, Cancellation)).DeleteAt =
                    Local(20, 0).ToUniversalTime();
            }
            else
            {
                (await database.Consents.SingleAsync(entity => entity.PatientId == team.PatientId, Cancellation))
                    .RevokedAt = _clock.Now;
            }

            await database.SaveChangesAsync(Cancellation);
        });

        await RunJobsAtAsync(Local(2, 20));

        Assert.Equal(["medication_changed"], await NoticeKindsAsync(team.Caregiver));
    }

    [Fact]
    public async Task Resumo_sai_as_20h_para_todos_no_fuso_do_paciente()
    {
        var (owner, _) = await SignUpAsync();
        var patientId = await CreatePatientAsync(owner);
        var (family, _) = await AddNewMemberAsync(patientId, Role.Family);
        await SetTimeZoneAsync(patientId, "America/Manaus");
        await AddItemAsync(owner, patientId, "medications", NewMedication());
        await ReadAsync(await PostRecordAsync(owner, patientId, NewRecord("incident")));

        await RunJobsAtAsync(Local(2, 21).AddMinutes(-1));
        Assert.Empty(await KindsOfAsync(owner, "daily_summary"));
        await RunJobsAtAsync(Local(2, 21));
        await RunJobsAsync();

        var summary = Assert.Single(await KindsOfAsync(owner, "daily_summary"));
        // Com duas pessoas no cuidado, o resumo também conta os horários vagos.
        Assert.StartsWith(
            "Tarefas até as 20h: 0 feitas, 0 não feitas, 2 sem registro.\nHorários vagos nos próximos 7 dias: ",
            Text(summary, "detail"));
        Assert.False(summary["pending"]!.GetValue<bool>());
        Assert.Single(await KindsOfAsync(family, "daily_summary"));
    }

    private Task SetTimeZoneAsync(Guid patientId, string timeZone) =>
        UsingDatabaseAsync(database => database.Database.ExecuteSqlAsync(
            $"""UPDATE "Patients" SET "TimeZone" = {timeZone} WHERE "Id" = {patientId}""", Cancellation));

    private async Task RunJobsAtAsync(DateTimeOffset now)
    {
        await AdvanceToAsync(now);
        await RunJobsAsync();
    }

    /// <summary>Entra de novo, porque o salto do relógio vence o acesso.</summary>
    private async Task AdvanceToAsync(DateTimeOffset now)
    {
        // O relógio de verdade entrega UTC.
        _clock.Now = now.ToUniversalTime();
        foreach (var (client, email) in _accounts)
        {
            var response = await client.PostAsJsonAsync(
                "/api/v1/auth/sign-in", new { email, password = "senha-boa-1" }, Cancellation);
            Authorize(client, await response.Content.ReadFromJsonAsync<Session>(Cancellation));
        }
    }

    private static async Task<JsonNode[]> KindsOfAsync(HttpClient client, string kind) =>
        [.. (await InboxAsync(client)).Where(item => Text(item, "kind") == kind)];
}
