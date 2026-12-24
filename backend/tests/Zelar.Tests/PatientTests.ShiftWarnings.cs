using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using Zelar.Api.Modules.Team;

namespace Zelar.Tests;

/// <summary>Os avisos de jornada. 7/1/2030 é uma segunda.</summary>
public sealed partial class PatientTests
{
    [Fact]
    public async Task C5_9_Descanso_10h59_avisa_11h_nao()
    {
        var (owner, patientId, _, caregiverId) = await CareTeamAsync(Role.Caregiver);
        await ScheduleAsync(owner, patientId, NewShift(caregiverId, Local(7, 8), Local(7, 16)));

        var after = await CheckAsync(owner, patientId, NewShift(caregiverId, Local(8, 3), Local(8, 7)));
        var tooSoon = await CheckAsync(
            owner, patientId, NewShift(caregiverId, Local(8, 3).AddMinutes(-1), Local(8, 7)));
        var tooLate = await CheckAsync(
            owner, patientId, NewShift(caregiverId, Local(6, 18), Local(6, 21).AddMinutes(1)));

        Assert.Empty(after);
        Assert.Equal(["short_rest"], tooSoon);
        Assert.Equal(["short_rest"], tooLate);
    }

    [Fact]
    public async Task C5_9_12x36_sem_acordo()
    {
        var (owner, patientId, _, caregiverId) = await CareTeamAsync(Role.Caregiver);
        var shift = NewShift(
            caregiverId, Local(7, 7), Local(7, 19), """{"kind":"rotation","hoursOn":12,"hoursOff":36}""");

        var without = await CheckAsync(owner, patientId, shift);
        var saved = await PostShiftAsync(owner, patientId, shift);
        shift["agreementOnFile"] = true;
        var (_, otherId) = await AddNewMemberAsync(patientId, Role.Caregiver);
        shift["caregiverId"] = otherId;
        var with = await CheckAsync(owner, patientId, shift);

        Assert.Contains("rotation_without_agreement", without);
        Assert.Equal(HttpStatusCode.Created, saved.StatusCode);
        // O 12x36 passa de 44 h nas semanas de quatro plantões.
        Assert.Equal(["over_44h", "overlap"], with);
    }

    [Fact]
    public async Task C5_9_44h_nao_avisa_44h01_avisa()
    {
        var (owner, patientId, _, caregiverId) = await CareTeamAsync(Role.Caregiver);
        foreach (var day in new[] { 7, 8, 9, 10 })
        {
            await ScheduleAsync(owner, patientId, NewShift(caregiverId, Local(day, 8), Local(day, 16)));
        }

        var exact = await CheckAsync(owner, patientId, NewShift(caregiverId, Local(13, 8), Local(13, 20)));
        var over = await CheckAsync(
            owner, patientId, NewShift(caregiverId, Local(13, 8), Local(13, 20).AddMinutes(1)));
        var nextWeek = await CheckAsync(owner, patientId, NewShift(caregiverId, Local(14, 8), Local(15, 8)));

        Assert.Empty(exact);
        Assert.Equal(["over_44h"], over);
        Assert.Empty(nextWeek);
    }

    [Fact]
    public async Task C5_9_Soma_outros_pacientes_sem_expor()
    {
        var (owner, ownerId) = await SignUpAsync();
        var patientId = await CreatePatientAsync(owner);
        var (_, caregiverId) = await AddNewMemberAsync(patientId, Role.Caregiver);
        var (otherOwner, _) = await SignUpAsync();
        var otherPatientId = await CreatePatientAsync(otherOwner);
        await AddMemberAsync(caregiverId, otherPatientId, Role.Caregiver);
        foreach (var day in new[] { 7, 8 })
        {
            await ScheduleAsync(otherOwner, otherPatientId, NewShift(caregiverId, Local(day, 0), Local(day + 1, 0)));
        }

        var shift = NewShift(caregiverId, Local(9, 8), Local(9, 9));

        var hidden = await CheckAsync(owner, patientId, shift);
        await AddMemberAsync(ownerId, otherPatientId, Role.Responsible);
        var response = await PostCheckAsync(owner, patientId, shift);

        // A agenda de outra família não aparece nem pelos códigos.
        Assert.Empty(hidden);
        Assert.Equal("""["short_rest","over_44h"]""", (await ReadAsync(response)).ToJsonString());
    }

    [Fact]
    public async Task C5_9_Turnos_simultaneos_nao_contam_em_dobro()
    {
        var (owner, patientId, _, caregiverId) = await CareTeamAsync(Role.Caregiver);
        var spouseId = await CreatePatientAsync(owner);
        await AddMemberAsync(caregiverId, spouseId, Role.Caregiver);
        foreach (var day in new[] { 7, 8, 9 })
        {
            await ScheduleAsync(owner, spouseId, NewShift(caregiverId, Local(day, 8), Local(day, 16)));
            await ScheduleAsync(owner, patientId, NewShift(caregiverId, Local(day, 8), Local(day, 16)));
        }

        var warnings = await CheckAsync(owner, patientId, NewShift(caregiverId, Local(11, 8), Local(11, 16)));

        Assert.Empty(warnings);
    }

    [Fact]
    public async Task C5_9_Edicao_nao_avalia_dias_que_nao_serao_recriados()
    {
        var (owner, patientId, _, caregiverId) = await CareTeamAsync(Role.Caregiver);
        var (_, otherId) = await AddNewMemberAsync(patientId, Role.Caregiver);
        var series = NewShift(caregiverId, Local(7, 8), Local(7, 9), Daily);
        var created = (await ReadAsync(await PostShiftAsync(owner, patientId, series))).AsArray();
        await DeleteShiftAsync(owner, patientId, created[2]!);
        await ScheduleAsync(owner, patientId, NewShift(otherId, Local(9, 8), Local(9, 9)));

        var warnings = await CheckAsync(
            owner, patientId, series, $"?shiftId={Id(created[0]!)}&scope=following");

        Assert.Empty(warnings);
    }

    [Fact]
    public async Task C5_9_Serie_avalia_8_semanas()
    {
        var (owner, patientId, _, caregiverId) = await CareTeamAsync(Role.Caregiver);
        var (_, otherId) = await AddNewMemberAsync(patientId, Role.Caregiver);
        var weekly = NewShift(caregiverId, Local(7, 8), Local(7, 9), """{"kind":"every_n_days","every":7}""");
        var eighth = Local(7, 8).AddDays(7 * 7);
        await ScheduleAsync(owner, patientId, NewShift(otherId, eighth.AddDays(7), eighth.AddDays(7).AddHours(1)));

        var beyond = await CheckAsync(owner, patientId, weekly);
        await ScheduleAsync(owner, patientId, NewShift(otherId, eighth, eighth.AddHours(1)));
        var within = await CheckAsync(owner, patientId, weekly);

        Assert.Empty(beyond);
        Assert.Equal(["overlap"], within);
    }

    [Theory]
    [InlineData("this")]
    [InlineData("following")]
    public async Task C5_9_Na_edicao_ignora_o_turno_editado(string scope)
    {
        var (owner, patientId, _, caregiverId) = await CareTeamAsync(Role.Caregiver);
        var created = await SeriesAsync(owner, patientId, caregiverId, firstDay: 7);
        var change = NewShift(
            caregiverId, Local(7, 9), Local(7, 17), scope == "this" ? """{"kind":"none"}""" : Daily);

        var asNew = await CheckAsync(owner, patientId, change);
        var asEdit = await CheckAsync(owner, patientId, change, $"?shiftId={Id(created[0]!)}&scope={scope}");

        Assert.Contains("short_rest", asNew);
        // Os demais dias da série, ou os da nova, continuam somando na semana.
        Assert.Equal(["over_44h"], asEdit);
    }

    [Fact]
    public async Task Avisos_so_para_o_responsavel_e_sobre_quem_cuida()
    {
        var (owner, patientId, caregiver, caregiverId) = await CareTeamAsync(Role.Caregiver);
        var (family, familyId) = await AddNewMemberAsync(patientId, Role.Family);
        var (stranger, strangerId) = await SignUpAsync();
        var shift = NewShift(caregiverId, Local(7, 8), Local(7, 16));

        await AssertErrorAsync(
            await PostCheckAsync(caregiver, patientId, shift), HttpStatusCode.Forbidden, "forbidden");
        await AssertErrorAsync(
            await PostCheckAsync(family, patientId, shift), HttpStatusCode.Forbidden, "forbidden");
        await AssertErrorAsync(
            await PostCheckAsync(stranger, patientId, shift), HttpStatusCode.NotFound, "not_found");
        foreach (var other in new[] { familyId, strangerId })
        {
            shift["caregiverId"] = other;
            await AssertErrorAsync(
                await PostCheckAsync(owner, patientId, shift), HttpStatusCode.Conflict, "not_a_caregiver");
        }

        shift["end"] = shift["start"]!.DeepClone();
        await AssertErrorAsync(
            await PostCheckAsync(owner, patientId, shift), HttpStatusCode.BadRequest, "validation");
    }

    private static Task<HttpResponseMessage> PostCheckAsync(
        HttpClient client, Guid patientId, JsonObject shift, string query = "") =>
        client.PostAsJsonAsync(Route(patientId, $"shifts/check{query}"), shift, Cancellation);

    private static async Task<string[]> CheckAsync(
        HttpClient client, Guid patientId, JsonObject shift, string query = "") =>
        [.. (await ReadAsync(await PostCheckAsync(client, patientId, shift, query))).AsArray()
            .Select(warning => warning!.GetValue<string>())];
}
