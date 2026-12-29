using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using Zelar.Api.Modules.Team;

namespace Zelar.Tests;

public sealed partial class PatientTests
{
    private const string Morning = $"{Day}|08:00";
    private const string Evening = $"{Day}|20:00";

    /// <summary>Um cuidador em turno desde as 07:00; o relógio está às 23:00 quando a cena fica pronta.</summary>
    private sealed record Care(
        HttpClient Owner, Guid PatientId, HttpClient Caregiver, HttpClient Next, JsonNode Medication, JsonNode Shift)
    {
        public string Task(string at) => $"{Medication["id"]}|{at}";
    }

    [Fact]
    public async Task Passagem_completa_do_encerramento_a_leitura()
    {
        var care = await CareAsync();
        await ChangeStrengthAsync(care);
        var end = NewEnd(note: "Reclamou do joelho", WontDo(care.Task(Morning), "Estava dormindo"));

        var ended = await ReadAsync(await EndAsync(care, end));
        await ReadAsync(await StartShiftAsync(care.Next, care.PatientId, NewStart()));
        var received = await ToReceiveAsync(care.Next, care.PatientId);

        Assert.Equal("done", Text(ended["shift"]!, "status"));
        Assert.Equal(Id(end["handoff"]!), Id(received));
        Assert.Equal("Reclamou do joelho", Text(received, "note"));
        Assert.Contains("Losartana 50 mg: não dado. Motivo: Estava dormindo", Text(received, "summary"));
        Assert.Equal(["wontDo", "pass"], received["pending"]!.AsArray().Select(p => Text(p!["decision"]!, "decision")));
        var change = Assert.Single(
            received["planChanges"]!.AsArray(), change => Text(change!, "description").StartsWith("Mudou"));
        Assert.True(change!["medication"]!.GetValue<bool>());
        Assert.Equal(["08:00"], received["upcoming"]!.AsArray().Select(item => Text(item!, "time")));
        Assert.Null(received["originalSummary"]);
        Assert.Null(received["readAt"]);

        Assert.Equal(HttpStatusCode.NoContent, (await ReadHandoffAsync(care.Next, care, received)).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await ReadHandoffAsync(care.Next, care, received)).StatusCode);
        var seen = await ToReceiveAsync(care.Owner, care.PatientId);
        Assert.Equal(Text(received, "summary"), Text(seen, "originalSummary"));
        Assert.NotNull((await ToReceiveAsync(care.Next, care.PatientId))["readAt"]);
    }

    [Fact]
    public async Task C5_10_Registra_sem_ter_lido()
    {
        var care = await CareAsync();
        await ReadAsync(await EndAsync(care, NewEnd()));
        await ReadAsync(await StartShiftAsync(care.Next, care.PatientId, NewStart()));

        var response = await PostRecordAsync(care.Next, care.PatientId, NewRecord());

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
    }

    [Fact]
    public async Task C8_1_Resumo_so_com_fatos_registrados()
    {
        var care = await CareAsync();
        var empty = await GetAsync(care.Caregiver, Route(care.PatientId, "handoffs/draft"));
        await ReadAsync(await PostRecordAsync(care.Caregiver, care.PatientId, NewDose(care.Task(Morning))));
        await ReadAsync(await PostRecordAsync(care.Caregiver, care.PatientId, NewRecord("incident")));
        var meal = NewRecord();
        meal["data"] = JsonNode.Parse(
            """{"type": "meal", "food": "Sopa", "accepted": "half", "fluidsMl": 200}""");
        await ReadAsync(await PostRecordAsync(care.Caregiver, care.PatientId, meal));
        var cough = NewRecord();
        cough["data"] = JsonNode.Parse("""{"type": "other"}""");
        cough["note"] = " Tosse\nseca ";
        await ReadAsync(await PostRecordAsync(care.Caregiver, care.PatientId, cough));

        var draft = await GetAsync(care.Caregiver, Route(care.PatientId, "handoffs/draft"));

        Assert.Equal("", Text(empty, "summary"));
        Assert.Equal(
            "23:00 Ocorrência: queda (leve). Queda\n23:00 Cuidado: observação: Tosse seca\nTarefas feitas: 1 de 2.\n"
                + "23:00 Refeição: Sopa, comeu metade, 200 ml",
            Text(draft, "summary"));
        Assert.Equal([care.Task(Evening)], draft["pending"]!.AsArray().Select(pending => Text(pending!, "id")));
    }

    [Fact]
    public async Task Primeiro_turno_devolve_204()
    {
        var care = await CareAsync();

        var response = await care.Caregiver.GetAsync(Route(care.PatientId, "handoffs/to-receive"), Cancellation);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
    }

    [Fact]
    public async Task C8_5_Resumo_editado_fica_ao_lado_do_original()
    {
        var care = await CareAsync();
        await ReadAsync(await PostRecordAsync(care.Caregiver, care.PatientId, NewRecord("incident")));
        var end = NewEnd(note: null);
        end["handoff"]!["summary"] = "Tudo tranquilo";

        await ReadAsync(await EndAsync(care, end));
        var seen = await ToReceiveAsync(care.Owner, care.PatientId);

        Assert.Equal("Tudo tranquilo", Text(seen, "summary"));
        Assert.Contains("queda", Text(seen, "originalSummary"));
        Assert.Equal("Carla", Text(seen, "summaryEditedBy"));
    }

    private async Task<Care> CareAsync()
    {
        var (owner, _) = await SignUpAsync();
        var patientId = await CreatePatientAsync(owner);
        var (caregiver, caregiverId) = await SignUpAsync();
        var (next, nextId) = await SignUpAsync();
        // Os acessos valem 15 min a partir de agora: voltar o relógio não os vence.
        var evening = _clock.Now;
        _clock.Now = evening.AddHours(-16);
        await AddMemberAsync(caregiverId, patientId, Role.Caregiver);
        await AddMemberAsync(nextId, patientId, Role.Caregiver);
        _clock.Now = _clock.Now.AddMinutes(1);
        var medication = await AddItemAsync(owner, patientId, "medications", NewMedication());
        var shift = await ReadAsync(await StartShiftAsync(caregiver, patientId, NewStart()));
        _clock.Now = evening;
        return new(owner, patientId, caregiver, next, medication, shift);
    }

    /// <returns>A versão nova do remédio.</returns>
    private async Task<Guid> ChangeStrengthAsync(Care care)
    {
        await ReadAsync(await PutItemAsync(
            care.Owner, care.PatientId, "medications", care.Medication, NewMedication(strength: "100 mg")));
        var id = Guid.Empty;
        await UsingDatabaseAsync(async database => id = (await database.PlanItemVersions
            .Where(version => version.PlanItemId == Id(care.Medication))
            .OrderByDescending(version => version.PlanVersion)
            .FirstAsync(Cancellation)).Id);
        return id;
    }

    private JsonObject NewEnd(string? note, params JsonObject[] decisions)
    {
        var end = NewEnd();
        var handoff = new JsonObject
        {
            ["id"] = Guid.CreateVersion7(),
            ["decisions"] = new JsonArray([.. decisions]),
        };
        if (note is not null)
        {
            handoff["note"] = note;
        }

        end["handoff"] = handoff;
        return end;
    }

    private static JsonObject WontDo(string pendingId, string reason) =>
        new() { ["pendingId"] = pendingId, ["decision"] = "wontDo", ["reason"] = reason };

    private static Task<HttpResponseMessage> EndAsync(Care care, JsonObject end) =>
        EndShiftAsync(care.Caregiver, care.PatientId, care.Shift, end);

    private static Task<JsonNode> ToReceiveAsync(HttpClient client, Guid patientId) =>
        GetAsync(client, Route(patientId, "handoffs/to-receive"));

    private Task<HttpResponseMessage> ReadHandoffAsync(HttpClient client, Care care, JsonNode handoff) =>
        client.PostAsJsonAsync(
            Route(care.PatientId, $"handoffs/{Id(handoff)}/read"), new { readAt = _clock.Now }, Cancellation);
}
