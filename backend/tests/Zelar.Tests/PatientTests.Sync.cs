using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using Zelar.Api.Modules.Records;
using Zelar.Api.Modules.Team;

namespace Zelar.Tests;

public sealed partial class PatientTests
{
    [Fact]
    public async Task C10_1_Reenvio_nao_duplica()
    {
        var (owner, _) = await SignUpAsync();
        var patientId = await CreatePatientAsync(owner);
        var watcher = (await AddNewMemberAsync(patientId, Role.Responsible)).Client;
        var dose = NewDose(await MedicationTaskAsync(owner, patientId), "notDone");
        dose["reason"] = "Recusou";
        var saved = await ReadAsync(await PostRecordAsync(owner, patientId, NewRecord()));
        var removed = await ReadAsync(await PostRecordAsync(owner, patientId, NewRecord()));
        var change = NewChange(saved);
        change["id"] = saved["id"]!.DeepClone();
        JsonObject[] items =
        [
            Item(patientId, dose),
            Item(patientId, change, "update"),
            Item(patientId, UndoPayload(removed), "delete"),
        ];

        var first = await SendAsync(owner, items);
        var afterFirst = await DatabaseStateAsync(patientId);
        var second = await SendAsync(owner, items);

        Assert.Equal(["accepted", "accepted", "accepted"], first.Select(result => Text(result, "outcome")));
        Assert.Equal(["duplicate", "duplicate", "duplicate"], second.Select(result => Text(result, "outcome")));
        Assert.Equal(afterFirst, await DatabaseStateAsync(patientId));
        Assert.Equal(["medication_changed", "medication_missed"], await NoticeKindsAsync(watcher));
    }

    [Fact]
    public async Task C10_2_Fila_respeita_a_ordem()
    {
        var (owner, _) = await SignUpAsync();
        var patientId = await CreatePatientAsync(owner);
        var taskId = await MedicationTaskAsync(owner, patientId);
        var first = NewDose(taskId);
        var second = NewDose(taskId);
        var undone = NewRecord();

        var results = await SendAsync(
            owner, Item(patientId, first), Item(patientId, second), Item(patientId, undone),
            Item(patientId, UndoPayload(undone), "delete"));

        Assert.Equal(["accepted", "flagged", "accepted", "accepted"], results.Select(result => Text(result, "outcome")));
        var task = (await GetAsync(owner, Route(patientId, $"tasks?date={Day}"))).AsArray()
            .Single(task => Text(task!, "id") == taskId)!;
        Assert.Equal(Id(first), Id(task["record"]!));
        Assert.NotNull((await GetAsync(owner, Route(patientId, $"records/{Id(undone)}")))["deletedAt"]);
    }

    [Fact]
    public async Task C10_3_Guarda_tres_horas()
    {
        var (owner, _) = await SignUpAsync();
        var patientId = await CreatePatientAsync(owner);
        var draft = NewRecord(at: _clock.Now.AddHours(-3));
        draft["createdAt"] = _clock.Now.AddHours(-2);

        await SendAsync(owner, Item(patientId, draft));

        var record = await GetAsync(owner, Route(patientId, $"records/{Id(draft)}"));
        Assert.Equal(
            [_clock.Now.AddHours(-3), _clock.Now.AddHours(-2), _clock.Now],
            new[] { "at", "createdAt", "receivedAt" }.Select(field => record[field]!.GetValue<DateTimeOffset>()));
    }

    [Theory]
    [InlineData(-6)]
    [InlineData(6)]
    public async Task C10_3_Relogio_divergente_marca_conferir_hora(int minutes)
    {
        var (owner, _) = await SignUpAsync();
        var patientId = await CreatePatientAsync(owner);

        var response = await SendAtAsync(owner, _clock.Now.AddMinutes(minutes), Item(patientId, NewRecord()));
        using var direct = new HttpRequestMessage(HttpMethod.Post, Route(patientId, "records"))
        {
            Content = JsonContent.Create(NewRecord()),
        };
        direct.Headers.Add("X-Device-Time", _clock.Now.AddMinutes(minutes).ToString("O"));
        var posted = await ReadAsync(await owner.SendAsync(direct, Cancellation));

        var result = Assert.Single(response);
        Assert.Equal("flagged", Text(result, "outcome"));
        Assert.Equal("""["checkTime"]""", result["flags"]!.ToJsonString());
        Assert.Equal("""["checkTime"]""", posted["flags"]!.ToJsonString());
    }

    [Fact]
    public async Task C10_3_Lancamento_no_futuro_marca_conferir_hora_no_post_direto()
    {
        var (owner, _) = await SignUpAsync();
        var patientId = await CreatePatientAsync(owner);
        var draft = NewRecord(at: _clock.Now.AddDays(30));
        draft["createdAt"] = _clock.Now.AddDays(30);

        var record = await ReadAsync(await PostRecordAsync(owner, patientId, draft));

        Assert.Equal("""["checkTime"]""", record["flags"]!.ToJsonString());
    }

    [Fact]
    public async Task C10_3_Fila_antiga_com_relogio_certo_nao_marca()
    {
        var (owner, _) = await SignUpAsync();
        var patientId = await CreatePatientAsync(owner);
        var draft = NewRecord(at: _clock.Now.AddHours(-20));
        draft["createdAt"] = _clock.Now.AddHours(-20);

        var result = Assert.Single(await SendAsync(owner, Item(patientId, draft)));

        Assert.Equal("accepted", Text(result, "outcome"));
    }

    [Fact]
    public async Task C10_4_Dose_dupla_mantem_os_dois()
    {
        var (owner, _) = await SignUpAsync();
        var patientId = await CreatePatientAsync(owner);
        var (caregiver, caregiverId) = await SignUpAsync();
        await AddMemberAsync(caregiverId, patientId, Role.Caregiver);
        var taskId = await MedicationTaskAsync(owner, patientId);
        var first = NewDose(taskId);

        await SendAsync(owner, Item(patientId, first));
        var result = Assert.Single(await SendAsync(caregiver, Item(patientId, NewDose(taskId))));

        Assert.Equal("flagged", Text(result, "outcome"));
        Assert.Equal("""["possibleDoubleDose"]""", result["flags"]!.ToJsonString());
        var record = await GetAsync(owner, Route(patientId, $"records/{Id(first)}"));
        Assert.Equal("""["possibleDoubleDose"]""", record["flags"]!.ToJsonString());
        Assert.Equal(["record_to_check"], await NoticeKindsAsync(owner));
    }

    [Fact]
    public async Task C10_4_Se_necessario_acima_do_limite_entra_marcado()
    {
        var (owner, _) = await SignUpAsync();
        var patientId = await CreatePatientAsync(owner);
        var watcher = (await AddNewMemberAsync(patientId, Role.Responsible)).Client;
        var taskId = await AsNeededTaskAsync(owner, patientId);

        var results = await SendAsync(owner, Item(patientId, NewDose(taskId)), Item(patientId, NewDose(taskId)));

        Assert.Equal("""["overLimit"]""", results[1]["flags"]!.ToJsonString());
        Assert.Equal(["medication_changed", "record_to_check"], await NoticeKindsAsync(watcher));
    }

    [Theory]
    [InlineData("changed")]
    [InlineData("suspended")]
    [InlineData("deleted")]
    public async Task C10_5_Remedio_mudado_marca_para_conferir(string change)
    {
        var (owner, _) = await SignUpAsync();
        var patientId = await CreatePatientAsync(owner);
        var watcher = (await AddNewMemberAsync(patientId, Role.Responsible)).Client;
        var item = await AddItemAsync(owner, patientId, "medications", NewMedication());
        var other = await AddItemAsync(owner, patientId, "medications", NewMedication("Metformina", "850 mg"));
        var response = change switch
        {
            "changed" => await PutItemAsync(
                owner, patientId, "medications", item, NewMedication("Losartana", "100 mg")),
            "suspended" => await SuspendAsync(owner, patientId, "medications", item, "Pressão baixa"),
            _ => await DeleteItemAsync(owner, patientId, "medications", item),
        };
        Assert.True(response.IsSuccessStatusCode);
        // O aparelho ficou com o plano anterior à mudança.
        JsonObject Queued(JsonNode planItem, string time)
        {
            var draft = NewDose($"{planItem["id"]}|{Day}|{time}");
            draft["planVersion"] = 2;
            return draft;
        }

        var results = await SendAsync(
            owner, Item(patientId, Queued(item, "20:00")), Item(patientId, Queued(other, "20:00")));

        Assert.Equal("""["planChanged"]""", results[0]["flags"]!.ToJsonString());
        Assert.Equal("accepted", Text(results[1], "outcome"));
        Assert.Equal(["medication_changed", "medication_changed", "record_to_check"], await NoticeKindsAsync(watcher));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task C10_5_Dose_anterior_a_mudanca_que_o_aparelho_nao_viu_e_marcada(bool queued)
    {
        var (owner, _) = await SignUpAsync();
        var patientId = await CreatePatientAsync(owner);
        var item = await AddItemAsync(owner, patientId, "medications", NewMedication());
        _clock.Now = _clock.Now.AddMinutes(2);
        // Dada sem internet, dois minutos antes de o plano mudar.
        var draft = NewDose($"{item["id"]}|{Day}|20:00");
        (draft["at"], draft["createdAt"], draft["planVersion"]) = (_clock.Now, _clock.Now, 1);
        _clock.Now = _clock.Now.AddMinutes(2);
        var changed = await PutItemAsync(owner, patientId, "medications", item, NewMedication("Losartana", "100 mg"));
        Assert.True(changed.IsSuccessStatusCode);

        var flags = queued
            ? Assert.Single(await SendAsync(owner, Item(patientId, draft)))["flags"]
            : (await ReadAsync(await PostRecordAsync(owner, patientId, draft)))["flags"];

        Assert.Equal("""["planChanged"]""", flags!.ToJsonString());
    }

    [Fact]
    public async Task C10_6_Recusado_devolve_motivo_e_dependente_retido()
    {
        var (owner, _) = await SignUpAsync();
        var patientId = await CreatePatientAsync(owner);
        var refused = Item(patientId, NewRecord(status: "notDone"));
        var dependent = Item(patientId, NewRecord());
        dependent["dependsOn"] = refused["id"]!.DeepClone();
        var chained = Item(patientId, NewRecord());
        chained["dependsOn"] = dependent["id"]!.DeepClone();
        var unknown = Item(patientId, NewRecord());
        unknown["kind"] = "unknown";
        var broken = Item(patientId, new JsonObject { ["id"] = Guid.CreateVersion7() });

        var results = await SendAsync(
            owner, refused, dependent, chained, unknown, broken, Item(Guid.CreateVersion7(), NewRecord()),
            Item(patientId, NewRecord()));

        Assert.Equal(
            ["reason_required", "dependency_rejected", "dependency_rejected", "unsupported_kind", "validation",
                "not_found", null],
            results.Select(result => result["code"]?.GetValue<string>()));
        Assert.Equal("Informe o motivo.", Text(results[0], "message"));
        Assert.Single((await GetExtraAsync(owner, patientId)).AsArray());
    }

    [Fact]
    public async Task C1_5_Consentimento_retirado_recusa_a_fila()
    {
        var (owner, _) = await SignUpAsync();
        var patientId = await CreatePatientAsync(owner);
        await owner.PostAsync($"{Route(patientId, "consent")}/revoke", null, Cancellation);

        var result = Assert.Single(await SendAsync(owner, Item(patientId, NewRecord())));

        Assert.Equal("consent_required", Text(result, "code"));
    }

    [Fact]
    public async Task C10_7_Anterior_a_remocao_e_aceito()
    {
        var (owner, _) = await SignUpAsync();
        var patientId = await CreatePatientAsync(owner);
        var (caregiver, caregiverId) = await SignUpAsync();
        await AddMemberAsync(caregiverId, patientId, Role.Caregiver, removedAt: _clock.Now.AddHours(-1));
        var before = NewRecord(at: _clock.Now.AddHours(-2));
        before["createdAt"] = _clock.Now.AddHours(-2);

        var results = await SendAsync(caregiver, Item(patientId, before), Item(patientId, NewRecord()));

        Assert.Equal("accepted", Text(results[0], "outcome"));
        Assert.Equal("forbidden", Text(results[1], "code"));
        await AssertErrorAsync(
            await PostRecordAsync(caregiver, patientId, before), HttpStatusCode.NotFound, "not_found");
    }

    [Theory]
    [InlineData("update")]
    [InlineData("delete")]
    public async Task C10_7_Ex_responsavel_nao_mexe_no_registro_alheio(string operation)
    {
        var (owner, _) = await SignUpAsync();
        var patientId = await CreatePatientAsync(owner);
        var (former, formerId) = await SignUpAsync();
        await AddMemberAsync(formerId, patientId, Role.Responsible, removedAt: _clock.Now.AddDays(-3));
        var record = await ReadAsync(await PostRecordAsync(owner, patientId, NewRecord()));
        var payload = operation == "update" ? NewChange(record) : UndoPayload(record);
        payload["id"] = Id(record);
        payload["createdAt"] = _clock.Now.AddDays(-4);
        if (operation == "update")
        {
            payload["at"] = _clock.Now.AddDays(-4);
        }

        var result = Assert.Single(await SendAsync(former, Item(patientId, payload, operation)));

        Assert.Equal("forbidden", Text(result, "code"));
        var saved = await GetAsync(owner, Route(patientId, $"records/{Id(record)}"));
        Assert.True(JsonNode.DeepEquals(record, saved), saved.ToJsonString());
    }

    [Fact]
    public async Task Reenvio_apos_consentimento_retirado_e_duplicado()
    {
        var (owner, _) = await SignUpAsync();
        var patientId = await CreatePatientAsync(owner);
        var corrected = await ReadAsync(await PostRecordAsync(owner, patientId, NewRecord()));
        var undone = await ReadAsync(await PostRecordAsync(owner, patientId, NewRecord()));
        var change = NewChange(corrected);
        change["id"] = Id(corrected);
        JsonObject[] items =
            [Item(patientId, change, "update"), Item(patientId, UndoPayload(undone), "delete")];
        await SendAsync(owner, items);
        await owner.PostAsync($"{Route(patientId, "consent")}/revoke", null, Cancellation);

        var results = await SendAsync(owner, items);

        Assert.Equal(["duplicate", "duplicate"], results.Select(result => Text(result, "outcome")));
    }

    [Fact]
    public async Task Falha_inesperada_recusa_so_o_item_e_desfaz_a_transacao()
    {
        var (owner, _) = await SignUpAsync();
        var patientId = await CreatePatientAsync(owner);
        // Uma falha que não é regra de negócio, só para as linhas com esta nota.
        await UsingDatabaseAsync(database => database.Database.ExecuteSqlRawAsync(
            """
            CREATE OR REPLACE FUNCTION fail_on_purpose() RETURNS trigger LANGUAGE plpgsql
                AS $$ BEGIN RAISE EXCEPTION 'falha proposital'; END $$;
            CREATE OR REPLACE TRIGGER fail_on_purpose AFTER INSERT ON "CareRecords"
                FOR EACH ROW WHEN (NEW."Note" = 'falha proposital') EXECUTE FUNCTION fail_on_purpose();
            """,
            Cancellation));
        var broken = NewRecord();
        broken["note"] = "falha proposital";
        var first = Item(patientId, broken);
        var dependent = Item(patientId, NewRecord());
        dependent["dependsOn"] = first["id"]!.DeepClone();

        var results = await SendAsync(owner, first, dependent, Item(patientId, NewRecord()));

        Assert.Equal(
            ["internal_error", "dependency_rejected", null],
            results.Select(result => result["code"]?.GetValue<string>()));
        Assert.Single((await GetExtraAsync(owner, patientId)).AsArray());
    }

    [Fact]
    public async Task Fila_com_mais_de_100_itens_e_recusada()
    {
        var (owner, _) = await SignUpAsync();
        var patientId = await CreatePatientAsync(owner);
        var items = Enumerable.Range(0, 101).Select(_ => Item(patientId, NewRecord())).ToArray();

        await AssertErrorAsync(
            await owner.PostAsJsonAsync("/api/v1/sync/outbox", new { sentAt = _clock.Now, items }, Cancellation),
            HttpStatusCode.BadRequest, "validation");
    }

    [Fact]
    public async Task C1_7_Removido_nao_le_na_sincronizacao()
    {
        var (owner, _) = await SignUpAsync();
        var patientId = await CreatePatientAsync(owner);
        await ReadAsync(await PostRecordAsync(owner, patientId, NewRecord()));
        var (removed, removedId) = await SignUpAsync();
        await AddMemberAsync(removedId, patientId, Role.Family, removedAt: _clock.Now);
        var (stranger, _) = await SignUpAsync();

        var changes = await GetAsync(removed, Changes(patientId));

        Assert.True(changes["accessRemoved"]!.GetValue<bool>());
        Assert.Empty(changes["records"]!.AsArray());
        Assert.Null(changes["plan"]);
        await AssertErrorAsync(
            await stranger.GetAsync(Changes(patientId), Cancellation), HttpStatusCode.NotFound, "not_found");
    }

    [Fact]
    public async Task Mudancas_comecam_em_7_dias_e_seguem_o_cursor()
    {
        var (owner, _) = await SignUpAsync();
        var patientId = await CreatePatientAsync(owner);
        var taskId = await MedicationTaskAsync(owner, patientId);
        var old = NewRecord(at: _clock.Now.AddDays(-9));
        var recent = NewRecord(at: _clock.Now.AddDays(-7));
        var dose = NewDose(taskId);
        foreach (var draft in new[] { old, recent, dose })
        {
            await ReadAsync(await PostRecordAsync(owner, patientId, draft));
        }

        var first = await GetAsync(owner, Changes(patientId));
        _clock.Now = _clock.Now.AddMinutes(10);
        // Pela folga de um minuto, o que acabou de ser gravado vem de novo.
        var again = await GetAsync(owner, Changes(patientId, first["cursor"]!.GetValue<string>()));
        var cursor = again["cursor"]!.GetValue<string>();
        var idle = await GetAsync(owner, Changes(patientId, cursor));
        // A dose dupla marca também o primeiro registro, que assim volta a ser enviado.
        var second = NewDose(taskId);
        await SendAsync(owner, Item(patientId, second), Item(patientId, UndoPayload(recent), "delete"));
        var next = await GetAsync(owner, Changes(patientId, cursor));

        Assert.False(first["accessRemoved"]!.GetValue<bool>());
        Assert.Equal(_clock.Now.AddMinutes(-1), DateTimeOffset.Parse(cursor, CultureInfo.InvariantCulture));
        Assert.Equal([Id(recent), Id(dose)], Ids(first));
        Assert.Single(first["plan"]!["medications"]!.AsArray());
        Assert.NotNull(first["plan"]!["contacts"]);
        Assert.Equal(3, Ids(again).Count());
        Assert.Empty(Ids(idle));
        Assert.Equal(new[] { Id(recent), Id(dose), Id(second) }.Order(), Ids(next).Order());
        Assert.NotNull(next["records"]!.AsArray().Single(row => Id(row!) == Id(recent))!["deletedAt"]);
    }

    [Fact]
    public async Task Mesmo_id_ao_mesmo_tempo_em_dois_pacientes_e_recusado()
    {
        var (owner, _) = await SignUpAsync();
        var patientId = await CreatePatientAsync(owner);
        var otherPatientId = await CreatePatientAsync(owner);
        var draft = NewRecord();

        var responses = await Task.WhenAll(
            PostRecordAsync(owner, patientId, draft), PostRecordAsync(owner, otherPatientId, draft));

        var refused = Assert.Single(responses, response => response.StatusCode != HttpStatusCode.Created);
        await AssertErrorAsync(refused, HttpStatusCode.Conflict, "id_in_use");
    }

    private static string Changes(Guid patientId, string? cursor = null) =>
        $"/api/v1/sync/changes?patientId={patientId}" + (cursor is null ? "" : $"&cursor={cursor}");

    private static Guid Id(JsonNode node) => node["id"]!.GetValue<Guid>();

    private static IEnumerable<Guid> Ids(JsonNode changes) =>
        changes["records"]!.AsArray().Select(record => Id(record!));

    private static JsonObject Item(Guid patientId, JsonObject payload, string operation = "create") => new()
    {
        ["id"] = Guid.CreateVersion7(),
        ["patientId"] = patientId,
        ["kind"] = "record",
        ["operation"] = operation,
        ["payload"] = payload.DeepClone(),
    };

    private JsonObject UndoPayload(JsonNode record) =>
        new() { ["id"] = record["id"]!.DeepClone(), ["createdAt"] = _clock.Now };

    private Task<JsonNode[]> SendAsync(HttpClient client, params JsonObject[] items) =>
        SendAtAsync(client, _clock.Now, items);

    private static async Task<JsonNode[]> SendAtAsync(
        HttpClient client, DateTimeOffset sentAt, params JsonObject[] items)
    {
        var body = new { sentAt, items };
        var response = await ReadAsync(await client.PostAsJsonAsync("/api/v1/sync/outbox", body, Cancellation));
        return [.. response["results"]!.AsArray().Select(result => result!)];
    }

    private async Task<string[]> DatabaseStateAsync(Guid patientId)
    {
        string[] state = [];
        await UsingDatabaseAsync(async database =>
        {
            var records = await database.CareRecords
                .Where(record => record.PatientId == patientId)
                .OrderBy(record => record.Id)
                .Select(record => $"{record.Id} {record.Version}")
                .ToListAsync(Cancellation);
            var edits = await database.RecordEdits.CountAsync(
                edit => database.CareRecords.Any(
                    record => record.Id == edit.RecordId && record.PatientId == patientId),
                Cancellation);
            state = [.. records, $"{edits}"];
        });
        return state;
    }
}
