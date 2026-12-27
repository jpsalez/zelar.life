using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using Zelar.Api.Modules.Records;
using Zelar.Api.Modules.Team;

namespace Zelar.Tests;

public sealed partial class PatientTests
{
    // O relógio está em 2030-01-02 02:00 UTC: 23:00 do dia 1 em São Paulo.
    private const string Day = "2030-01-01";

    [Fact]
    public async Task C1_5_Sem_consentimento_nao_grava()
    {
        var (owner, _) = await SignUpAsync();
        var patientId = await CreatePatientAsync(owner);
        var record = await ReadAsync(await PostRecordAsync(owner, patientId, NewRecord()));
        await owner.PostAsync($"{Route(patientId, "consent")}/revoke", null, Cancellation);

        foreach (var response in new[]
        {
            await PostRecordAsync(owner, patientId, NewRecord()),
            await PutRecordAsync(owner, patientId, record, NewChange(record)),
            await UndoRecordAsync(owner, patientId, record, _clock.Now),
        })
        {
            await AssertErrorAsync(response, HttpStatusCode.Conflict, "consent_required");
        }
    }

    [Fact]
    public async Task C3_2_Motivo_obrigatorio()
    {
        var (owner, _) = await SignUpAsync();
        var patientId = await CreatePatientAsync(owner);

        foreach (var status in new[] { "partial", "notDone", "notObserved" })
        {
            var draft = NewRecord(status: status);
            await AssertErrorAsync(
                await PostRecordAsync(owner, patientId, draft), HttpStatusCode.Conflict, "reason_required");
            draft["reason"] = "Recusou";
            var saved = await ReadAsync(await PostRecordAsync(owner, patientId, draft));
            Assert.Equal((status, "Recusou"), (Text(saved, "status"), Text(saved, "reason")));
        }

        // Em "feito" é o motivo do atraso: fica, mas não é exigido.
        var done = NewRecord();
        done["reason"] = " Estava dormindo ";
        Assert.Equal("Estava dormindo", Text(await ReadAsync(await PostRecordAsync(owner, patientId, done)), "reason"));
        Assert.Null((await ReadAsync(await PostRecordAsync(owner, patientId, NewRecord())))["reason"]);
    }

    [Theory]
    [InlineData(Role.Responsible, false)]
    [InlineData(Role.Caregiver, false)]
    [InlineData(Role.Family, true)]
    public async Task C3_4_Familiar_registra_e_leva_marca(Role role, bool byFamily)
    {
        var (owner, _) = await SignUpAsync();
        var patientId = await CreatePatientAsync(owner);
        var (client, userId) = await SignUpAsync();
        await AddMemberAsync(userId, patientId, role);

        var response = await PostRecordAsync(client, patientId, NewRecord());

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var record = await ReadAsync(response);
        Assert.Equal(byFamily, record["byFamily"]!.GetValue<bool>());
        Assert.True(record["offShift"]!.GetValue<bool>());
        Assert.Equal("form", record["by"]!["via"]!.GetValue<string>());
        var read = await GetAsync(owner, Route(patientId, $"records/{record["id"]}"));
        Assert.Equal(Text(record, "id"), Text(read, "id"));
    }

    [Fact]
    public async Task C3_5_Hora_futura_recusada()
    {
        var (owner, _) = await SignUpAsync();
        var patientId = await CreatePatientAsync(owner);

        await AssertErrorAsync(
            await PostRecordAsync(owner, patientId, NewRecord(at: _clock.Now.AddMinutes(1))),
            HttpStatusCode.Conflict, "future_time");
    }

    [Fact]
    public async Task C3_6_Retroativo_acima_de_24h_so_responsavel()
    {
        var (owner, _) = await SignUpAsync();
        var patientId = await CreatePatientAsync(owner);
        var (caregiver, caregiverId) = await SignUpAsync();
        await AddMemberAsync(caregiverId, patientId, Role.Caregiver);
        var old = _clock.Now.AddHours(-25);

        await AssertErrorAsync(
            await PostRecordAsync(caregiver, patientId, NewRecord(at: old)),
            HttpStatusCode.Conflict, "retroactive_limit");
        await ReadAsync(await PostRecordAsync(owner, patientId, NewRecord(at: old)));
    }

    [Fact]
    public async Task C3_6_Conta_o_lancamento_e_nao_o_envio()
    {
        var (owner, _) = await SignUpAsync();
        var patientId = await CreatePatientAsync(owner);
        var (caregiver, caregiverId) = await SignUpAsync();
        await AddMemberAsync(caregiverId, patientId, Role.Caregiver);
        var draft = NewRecord(at: _clock.Now.AddHours(-30));
        draft["createdAt"] = _clock.Now.AddHours(-29);

        var record = await ReadAsync(await PostRecordAsync(caregiver, patientId, draft));

        Assert.Equal(_clock.Now, record["receivedAt"]!.GetValue<DateTimeOffset>());
    }

    [Fact]
    public async Task C3_7_Autor_corrige_ate_24h()
    {
        var (owner, _) = await SignUpAsync();
        var patientId = await CreatePatientAsync(owner);
        var (author, authorId) = await SignUpAsync();
        await AddMemberAsync(authorId, patientId, Role.Caregiver);
        var (other, otherId) = await SignUpAsync();
        await AddMemberAsync(otherId, patientId, Role.Family);
        var record = await ReadAsync(await PostRecordAsync(author, patientId, NewRecord()));
        var late = _clock.Now.AddHours(25);

        await AssertErrorAsync(
            await PutRecordAsync(other, patientId, record, NewChange(record)), HttpStatusCode.Forbidden, "forbidden");
        await AssertErrorAsync(
            await PutRecordAsync(author, patientId, record, NewChange(record, late)),
            HttpStatusCode.Conflict, "correction_window_closed");
        var withoutReason = NewChange(record);
        withoutReason["correctionReason"] = " ";
        await AssertErrorAsync(
            await PutRecordAsync(author, patientId, record, withoutReason),
            HttpStatusCode.Conflict, "reason_required");

        var corrected = await ReadAsync(await PutRecordAsync(author, patientId, record, NewChange(record)));
        await ReadAsync(await PutRecordAsync(owner, patientId, corrected, NewChange(corrected, late)));
    }

    [Fact]
    public async Task C3_7_Correcao_guarda_o_anterior()
    {
        var (owner, _) = await SignUpAsync();
        var patientId = await CreatePatientAsync(owner);
        var record = await ReadAsync(await PostRecordAsync(owner, patientId, NewRecord()));
        var change = NewChange(record);

        var corrected = await ReadAsync(await PutRecordAsync(owner, patientId, record, change));

        Assert.Equal("partial", Text(corrected, "status"));
        var correction = Assert.Single(corrected["corrections"]!.AsArray())!;
        Assert.Equal(("Carla", "Marquei errado"), (Text(correction, "name"), Text(correction, "reason")));
        Assert.Equal("done", correction["before"]!["status"]!.GetValue<string>());
        // Repetir com a versão antiga não corrige duas vezes.
        var problem = await AssertErrorAsync(
            await PutRecordAsync(owner, patientId, record, change), HttpStatusCode.Conflict, "conflict");
        Assert.Equal(1, problem.GetProperty("current").GetProperty("corrections").GetArrayLength());
        await UsingDatabaseAsync(async database => Assert.Equal(
            ["update"],
            await database.AuditEntries
                .Where(entry => entry.PatientId == patientId && entry.EntityType == nameof(CareRecord))
                .Select(entry => entry.Action)
                .ToListAsync(Cancellation)));
    }

    [Fact]
    public async Task C3_8_Desfazer_e_logico()
    {
        var (owner, _) = await SignUpAsync();
        var patientId = await CreatePatientAsync(owner);
        var (author, authorId) = await SignUpAsync();
        await AddMemberAsync(authorId, patientId, Role.Caregiver);
        var record = await ReadAsync(await PostRecordAsync(author, patientId, NewRecord()));

        await AssertErrorAsync(
            await UndoRecordAsync(author, patientId, record, _clock.Now.AddHours(25)),
            HttpStatusCode.Conflict, "undo_expired");
        for (var attempt = 0; attempt < 2; attempt++)
        {
            var response = await UndoRecordAsync(author, patientId, record, _clock.Now);
            Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        }

        Assert.NotNull((await GetAsync(owner, Route(patientId, $"records/{record["id"]}")))["deletedAt"]);
        Assert.Empty((await GetExtraAsync(owner, patientId)).AsArray());
        await AssertErrorAsync(
            await PutRecordAsync(owner, patientId, record, NewChange(record)), HttpStatusCode.NotFound, "not_found");
    }

    [Fact]
    public async Task C3_10_Segundo_registro_online_devolve_409()
    {
        var (owner, _) = await SignUpAsync();
        var patientId = await CreatePatientAsync(owner);
        var watcher = (await AddNewMemberAsync(patientId, Role.Responsible)).Client;
        var taskId = await MedicationTaskAsync(owner, patientId);
        var first = await ReadAsync(await PostRecordAsync(owner, patientId, NewDose(taskId)));
        var second = NewDose(taskId);

        var problem = await AssertErrorAsync(
            await PostRecordAsync(owner, patientId, second), HttpStatusCode.Conflict, "dose_already_recorded");
        Assert.Equal(Text(first, "id"), problem.GetProperty("current").GetProperty("id").GetString());
        second["confirmDuplicate"] = true;
        var duplicate = await ReadAsync(await PostRecordAsync(owner, patientId, second));

        var task = (await GetAsync(owner, Route(patientId, $"tasks?date={Day}"))).AsArray()
            .Single(task => Text(task!, "id") == taskId)!;
        Assert.Equal(Text(first, "id"), Text(task["record"]!, "id"));
        Assert.Equal("""["possibleDoubleDose"]""", task["record"]!["flags"]!.ToJsonString());
        Assert.Equal("""["possibleDoubleDose"]""", duplicate["flags"]!.ToJsonString());
        Assert.Equal(["medication_changed", "record_to_check"], await NoticeKindsAsync(watcher));

        // Desfeito o principal, o duplicado assume e a marca sai.
        await UndoRecordAsync(owner, patientId, first, _clock.Now);
        var remaining = await GetAsync(owner, Route(patientId, $"records/{duplicate["id"]}"));
        Assert.Equal("[]", remaining["flags"]!.ToJsonString());
        await AssertErrorAsync(
            await PostRecordAsync(owner, patientId, NewDose(taskId)),
            HttpStatusCode.Conflict, "dose_already_recorded");
    }

    [Fact]
    public async Task Duas_requisicoes_simultaneas_da_mesma_dose_gravam_uma()
    {
        var (owner, _) = await SignUpAsync();
        var patientId = await CreatePatientAsync(owner);
        var taskId = await MedicationTaskAsync(owner, patientId);

        var responses = await Task.WhenAll(
            PostRecordAsync(owner, patientId, NewDose(taskId)), PostRecordAsync(owner, patientId, NewDose(taskId)));

        Assert.Equal(
            [HttpStatusCode.Created, HttpStatusCode.Conflict],
            responses.Select(response => response.StatusCode).Order());
    }

    [Fact]
    public async Task Reenvio_simultaneo_do_mesmo_registro_nao_duplica()
    {
        var (owner, _) = await SignUpAsync();
        var patientId = await CreatePatientAsync(owner);
        var watcher = (await AddNewMemberAsync(patientId, Role.Responsible)).Client;
        var draft = NewRecord("incident");

        var responses = await Task.WhenAll(
            PostRecordAsync(owner, patientId, draft), PostRecordAsync(owner, patientId, draft));

        Assert.Equal(
            [HttpStatusCode.OK, HttpStatusCode.Created], responses.Select(response => response.StatusCode).Order());
        Assert.Equal(["incident"], await NoticeKindsAsync(watcher));
    }

    [Fact]
    public async Task Id_de_outro_autor_nao_e_aceito()
    {
        var (owner, _) = await SignUpAsync();
        var patientId = await CreatePatientAsync(owner);
        var (other, otherId) = await SignUpAsync();
        await AddMemberAsync(otherId, patientId, Role.Caregiver);
        var draft = NewRecord();
        await ReadAsync(await PostRecordAsync(owner, patientId, draft));

        var problem = await AssertErrorAsync(
            await PostRecordAsync(other, patientId, draft), HttpStatusCode.Conflict, "id_in_use");

        Assert.False(problem.TryGetProperty("current", out _));
    }

    [Fact]
    public async Task C2_8_Lancamento_anterior_tambem_conta_no_limite()
    {
        var (owner, _) = await SignUpAsync();
        var patientId = await CreatePatientAsync(owner);
        var taskId = await AsNeededTaskAsync(owner, patientId);
        await ReadAsync(await PostRecordAsync(owner, patientId, NewDose(taskId)));
        var earlier = NewDose(taskId);
        earlier["at"] = _clock.Now.AddHours(-1);

        await AssertErrorAsync(
            await PostRecordAsync(owner, patientId, earlier), HttpStatusCode.Conflict, "as_needed_limit");
        earlier["at"] = _clock.Now.AddHours(-24);
        await ReadAsync(await PostRecordAsync(owner, patientId, earlier));
    }

    [Fact]
    public async Task C2_8_Correcao_que_passa_a_contar_marca_o_limite()
    {
        var (owner, _) = await SignUpAsync();
        var patientId = await CreatePatientAsync(owner);
        var watcher = (await AddNewMemberAsync(patientId, Role.Responsible)).Client;
        var taskId = await AsNeededTaskAsync(owner, patientId);
        await ReadAsync(await PostRecordAsync(owner, patientId, NewDose(taskId)));
        var refused = NewDose(taskId, "notDone");
        refused["reason"] = "Recusou";
        var record = await ReadAsync(await PostRecordAsync(owner, patientId, refused));

        var corrected = await ReadAsync(await PutRecordAsync(owner, patientId, record, NewChange(record)));

        Assert.Equal("""["overLimit"]""", corrected["flags"]!.ToJsonString());
        // A correção tira o aviso de medicação não dada.
        Assert.Equal(["medication_changed", "record_to_check"], await NoticeKindsAsync(watcher));
    }

    [Fact]
    public async Task C2_8_Correcao_da_hora_marca_o_limite()
    {
        var (owner, _) = await SignUpAsync();
        var patientId = await CreatePatientAsync(owner);
        var watcher = (await AddNewMemberAsync(patientId, Role.Responsible)).Client;
        var taskId = await AsNeededTaskAsync(owner, patientId);
        var old = NewDose(taskId);
        old["at"] = _clock.Now.AddHours(-30);
        var record = await ReadAsync(await PostRecordAsync(owner, patientId, old));
        await ReadAsync(await PostRecordAsync(owner, patientId, NewDose(taskId)));
        var change = NewChange(record);
        change["at"] = _clock.Now.AddHours(-1);

        var corrected = await ReadAsync(await PutRecordAsync(owner, patientId, record, change));

        Assert.Equal("""["overLimit"]""", corrected["flags"]!.ToJsonString());
        Assert.Equal(["medication_changed", "record_to_check"], await NoticeKindsAsync(watcher));
    }

    [Fact]
    public async Task Dose_de_dia_futuro_e_recusada()
    {
        var (owner, _) = await SignUpAsync();
        var patientId = await CreatePatientAsync(owner);
        var medicationId = (await MedicationTaskAsync(owner, patientId)).Split('|')[0];
        var asNeededId = (await AsNeededTaskAsync(owner, patientId)).Split('|')[0];

        foreach (var taskId in new[] { $"{medicationId}|2030-01-03|20:00", $"{asNeededId}|2030-01-03" })
        {
            await AssertErrorAsync(
                await PostRecordAsync(owner, patientId, NewDose(taskId)), HttpStatusCode.BadRequest, "validation");
        }

        await ReadAsync(await PostRecordAsync(owner, patientId, NewDose($"{medicationId}|2030-01-02|08:00")));
    }

    [Fact]
    public async Task C2_8_Limite_exige_justificativa()
    {
        var (owner, _) = await SignUpAsync();
        var patientId = await CreatePatientAsync(owner);
        var watcher = (await AddNewMemberAsync(patientId, Role.Responsible)).Client;
        var taskId = await AsNeededTaskAsync(owner, patientId);
        await ReadAsync(await PostRecordAsync(owner, patientId, NewDose(taskId)));
        var draft = NewDose(taskId);

        await AssertErrorAsync(
            await PostRecordAsync(owner, patientId, draft), HttpStatusCode.Conflict, "as_needed_limit");
        draft["overLimitReason"] = "Dor forte";
        var record = await ReadAsync(await PostRecordAsync(owner, patientId, draft));

        Assert.Equal("""["overLimit"]""", record["flags"]!.ToJsonString());
        Assert.Equal(["medication_changed", "record_to_check"], await NoticeKindsAsync(watcher));
        var extra = (await GetExtraAsync(owner, patientId)).AsArray();
        Assert.Equal(["Dipirona 500 mg", "Dipirona 500 mg"], extra.Select(row => Text(row!, "taskTitle")));
    }

    [Fact]
    public async Task Medicacao_nao_dada_e_ocorrencia_avisam_uma_vez()
    {
        var (owner, _) = await SignUpAsync();
        var patientId = await CreatePatientAsync(owner);
        var watcher = (await AddNewMemberAsync(patientId, Role.Responsible)).Client;
        var dose = NewDose(await MedicationTaskAsync(owner, patientId), "notDone");
        dose["reason"] = "Recusou";

        var record = await ReadAsync(await PostRecordAsync(owner, patientId, dose));
        await ReadAsync(await PostRecordAsync(owner, patientId, dose));
        await ReadAsync(await PostRecordAsync(owner, patientId, NewRecord("incident")));
        var change = NewChange(record);
        change["status"] = "notDone";
        change["data"] = record["data"]!.DeepClone();
        await ReadAsync(await PutRecordAsync(owner, patientId, record, change));

        Assert.Equal(["incident", "medication_changed", "medication_missed"], await NoticeKindsAsync(watcher));
    }

    [Theory]
    [InlineData("data", """{"type": "visit"}""")]
    [InlineData("data", "{}")]
    [InlineData("data", """{"type": "incident", "description": "Queda", "severity": "mild"}""")]
    [InlineData("data", """{"type": "meal"}""")]
    [InlineData("data", """{"type": "vitals", "systolic": 1e999}""")]
    [InlineData("id", "\"00000000-0000-0000-0000-000000000000\"")]
    [InlineData("taskId", "\"abc\"")]
    [InlineData("at", "\"0001-01-01T00:00:00Z\"")]
    public async Task Registro_invalido_e_recusado(string field, string value)
    {
        var (owner, _) = await SignUpAsync();
        var patientId = await CreatePatientAsync(owner);
        var draft = NewRecord();
        draft[field] = JsonNode.Parse(value);

        await AssertErrorAsync(
            await PostRecordAsync(owner, patientId, draft), HttpStatusCode.BadRequest, "validation");
    }

    [Fact]
    public async Task Dose_fora_do_plano_ou_de_outro_paciente_e_recusada()
    {
        var (owner, _) = await SignUpAsync();
        var patientId = await CreatePatientAsync(owner);
        var taskId = await MedicationTaskAsync(owner, patientId);
        var itemId = taskId.Split('|')[0];
        var otherPatientId = await CreatePatientAsync(owner);

        foreach (var invalid in new[] { $"{itemId}|{Day}|09:00", $"{itemId}|{Day}" })
        {
            await AssertErrorAsync(
                await PostRecordAsync(owner, patientId, NewDose(invalid)), HttpStatusCode.BadRequest, "validation");
        }

        await AssertErrorAsync(
            await PostRecordAsync(owner, otherPatientId, NewDose(taskId)), HttpStatusCode.NotFound, "not_found");
    }

    [Fact]
    public async Task Membro_de_outro_paciente_nao_le_nem_muda_registros()
    {
        var (owner, _) = await SignUpAsync();
        var patientId = await CreatePatientAsync(owner);
        var record = await ReadAsync(await PostRecordAsync(owner, patientId, NewRecord()));
        var (stranger, _) = await SignUpAsync();
        var strangerPatientId = await CreatePatientAsync(stranger);

        foreach (var response in new[]
        {
            await stranger.GetAsync(Route(patientId, $"records/{record["id"]}"), Cancellation),
            await stranger.GetAsync(Route(patientId, $"records?date={Day}&scope=extra"), Cancellation),
            await PostRecordAsync(stranger, patientId, NewRecord()),
            await PutRecordAsync(stranger, patientId, record, NewChange(record)),
            await UndoRecordAsync(stranger, patientId, record, _clock.Now),
            await stranger.GetAsync(Route(strangerPatientId, $"records/{record["id"]}"), Cancellation),
            await UndoRecordAsync(stranger, strangerPatientId, record, _clock.Now),
        })
        {
            await AssertErrorAsync(response, HttpStatusCode.NotFound, "not_found");
        }
    }

    private static string Text(JsonNode node, string field) => node[field]!.GetValue<string>();

    private JsonObject NewRecord(string type = "mood", string status = "done", DateTimeOffset? at = null) => new()
    {
        ["id"] = Guid.CreateVersion7(),
        ["status"] = status,
        ["at"] = at ?? _clock.Now,
        ["createdAt"] = _clock.Now,
        ["data"] = JsonNode.Parse(type == "incident"
            ? """{"type": "incident", "category": "fall", "description": "Queda", "severity": "mild"}"""
            : """{"type": "mood", "mood": "normal"}"""),
    };

    private JsonObject NewDose(string taskId, string status = "done")
    {
        var draft = NewRecord(status: status);
        draft["taskId"] = taskId;
        draft["data"] = JsonNode.Parse("""{"type": "medication", "dose": "50 mg"}""");
        return draft;
    }

    private JsonObject NewChange(JsonNode record, DateTimeOffset? createdAt = null) => new()
    {
        ["status"] = "partial",
        ["reason"] = "Só metade",
        ["at"] = record["at"]!.DeepClone(),
        ["createdAt"] = createdAt ?? _clock.Now,
        ["data"] = record["data"]!.DeepClone(),
        ["version"] = record["version"]!.DeepClone(),
        ["correctionReason"] = "Marquei errado",
    };

    private async Task<string> AsNeededTaskAsync(HttpClient client, Guid patientId)
    {
        var medication = NewMedication("Dipirona", "500 mg");
        medication["schedule"] = JsonNode.Parse(
            """{"kind": "as_needed", "reason": "Dor", "minIntervalHours": 6, "maxPerDay": 1}""");
        return $"{(await AddItemAsync(client, patientId, "medications", medication))["id"]}|{Day}";
    }

    private async Task<string> MedicationTaskAsync(HttpClient client, Guid patientId) =>
        $"{(await AddItemAsync(client, patientId, "medications", NewMedication()))["id"]}|{Day}|20:00";

    private static Task<HttpResponseMessage> PostRecordAsync(HttpClient client, Guid patientId, JsonObject draft) =>
        client.PostAsJsonAsync(Route(patientId, "records"), draft, Cancellation);

    private static Task<HttpResponseMessage> PutRecordAsync(
        HttpClient client, Guid patientId, JsonNode record, JsonObject change) =>
        client.PutAsJsonAsync(Route(patientId, $"records/{record["id"]}"), change, Cancellation);

    private static Task<HttpResponseMessage> UndoRecordAsync(
        HttpClient client, Guid patientId, JsonNode record, DateTimeOffset createdAt) =>
        client.PostAsJsonAsync(Route(patientId, $"records/{record["id"]}/undo"), new { createdAt }, Cancellation);

    private static Task<JsonNode> GetExtraAsync(HttpClient client, Guid patientId) =>
        GetAsync(client, Route(patientId, $"records?date={Day}&scope=extra"));
}
