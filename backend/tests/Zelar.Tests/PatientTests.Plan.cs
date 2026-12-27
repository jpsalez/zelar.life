using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using Zelar.Api.Modules.Plan;
using Zelar.Api.Modules.Team;

namespace Zelar.Tests;

public sealed partial class PatientTests
{
    [Fact]
    public Task C2_2_Cuidador_nao_altera() => AssertOnlyReadsPlanAsync(Role.Caregiver);

    [Fact]
    public Task C2_2_Familiar_nao_altera() => AssertOnlyReadsPlanAsync(Role.Family);

    [Fact]
    public async Task C2_2_Nao_membro_recebe_404()
    {
        var (owner, _) = await SignUpAsync();
        var patientId = await CreatePatientAsync(owner);
        var (stranger, _) = await SignUpAsync();

        foreach (var request in PlanRequests(patientId).Append(new(HttpMethod.Get, Route(patientId, "plan"))))
        {
            await AssertErrorAsync(
                await stranger.SendAsync(request, Cancellation), HttpStatusCode.NotFound, "not_found");
        }
    }

    [Fact]
    public async Task R12_Janela_pode_terminar_no_dia_seguinte()
    {
        var (owner, _) = await SignUpAsync();
        var patientId = await CreatePatientAsync(owner);
        var routine = NewRoutine("bath");
        routine["timing"] = JsonNode.Parse("""{"kind": "window", "from": "23:00", "to": "00:30"}""");

        var item = await AddItemAsync(owner, patientId, "routines", routine);

        Assert.Equal("00:30", item["timing"]!["to"]!.GetValue<string>());
    }

    [Fact]
    public async Task C2_3_Historico_guarda_antes_e_depois()
    {
        var (owner, _) = await SignUpAsync();
        var patientId = await CreatePatientAsync(owner);
        var createdAt = _clock.Now;
        var item = await AddItemAsync(owner, patientId, "medications", NewMedication());
        _clock.Now += TimeSpan.FromMinutes(1);
        var changed = NewMedication();
        changed["schedule"] = JsonNode.Parse("""{"kind": "fixed", "times": ["20:00", "12:00", "08:00"]}""");
        item = await ReadAsync(await PutItemAsync(owner, patientId, "medications", item, changed));
        _clock.Now += TimeSpan.FromMinutes(1);
        item = await ReadAsync(await SuspendAsync(owner, patientId, "medications", item, "Trocada pelo médico"));
        _clock.Now += TimeSpan.FromMinutes(1);
        item = await ReadAsync(await ReactivateAsync(owner, patientId, "medications", item));
        _clock.Now += TimeSpan.FromMinutes(1);
        var deleted = await DeleteItemAsync(owner, patientId, "medications", item);
        Assert.Equal(HttpStatusCode.NoContent, deleted.StatusCode);

        var history = (await GetAsync(owner, Route(patientId, "plan/history"))).AsArray();

        const string Before = "1 comprimido às 08:00 e 20:00, todos os dias, após a refeição";
        const string After = "1 comprimido às 08:00, 12:00 e 20:00, todos os dias, após a refeição";
        Assert.Equal(
            [
                ("Excluiu Losartana 50 mg", After, null, null),
                ("Reativou Losartana 50 mg", "Suspenso", After, null),
                ("Suspendeu Losartana 50 mg", After, "Suspenso", "Trocada pelo médico"),
                ("Mudou Losartana 50 mg", Before, After, null),
                ("Adicionou Losartana 50 mg", null, (string?)Before, (string?)null),
            ],
            history.Select(entry => (
                entry!["what"]!.GetValue<string>(), entry["before"]?.GetValue<string>(),
                entry["after"]?.GetValue<string>(), entry["reason"]?.GetValue<string>())));
        Assert.All(history, entry => Assert.Equal("Carla", entry!["by"]!.GetValue<string>()));
        Assert.Equal(createdAt, history[^1]!["at"]!.GetValue<DateTimeOffset>());
        Assert.Equal(createdAt, history[^1]!["effectiveFrom"]!.GetValue<DateTimeOffset>());
        await UsingDatabaseAsync(async database => Assert.Equal(
            ["create", "delete", "reactivate", "suspend", "update"],
            await database.AuditEntries
                .Where(entry => entry.PatientId == patientId && entry.EntityType == nameof(PlanItem))
                .Select(entry => entry.Action)
                .Order()
                .ToListAsync(Cancellation)));
    }

    [Theory]
    [InlineData(
        """
            {"type": "bath", "name": "Banho", "timing": {"kind": "window", "from": "09:00", "to": "10:00"},
            "recurrence": {"kind": "weekdays", "days": [3, 1]}}
            """,
        "Banho, às segundas e quartas, entre 09:00 e 10:00")]
    [InlineData(
        """
            {"type": "vitals", "name": "Sinais", "timing": {"kind": "fixed", "time": "07:30"},
            "recurrence": {"kind": "every_n_days", "every": 2, "from": "2030-01-01"},
            "vitals": {"measure": ["glucose"], "critical": {}}}
            """,
        "Sinais às 07:30, a cada 2 dias a partir de 01/01. Mede glicose. Avisa a família se passar dos limites.")]
    public async Task R3_Routine_history_uses_the_screen_phrases(string routine, string expected)
    {
        var (owner, _) = await SignUpAsync();
        var patientId = await CreatePatientAsync(owner);
        await AddItemAsync(owner, patientId, "routines", JsonNode.Parse(routine)!.AsObject());

        var history = await GetAsync(owner, Route(patientId, "plan/history"));

        Assert.Equal(expected, history[0]!["after"]!.GetValue<string>());
    }

    [Theory]
    [InlineData(
        """{"kind": "interval", "everyHours": 1, "startsAt": "06:00"}""", "drops", 2.5,
        "2.5 gotas a cada 1 hora, a partir das 06:00, todos os dias, após a refeição")]
    [InlineData(
        """{"kind": "as_needed", "reason": "Dor ou febre", "minIntervalHours": 6, "maxPerDay": 4}""", "tablet", 1,
        "1 comprimido se dor ou febre, no mínimo 6 horas entre doses, até 4 por dia, após a refeição")]
    public async Task R3_Medication_history_uses_the_screen_phrases(
        string schedule, string form, double amount, string expected)
    {
        var (owner, _) = await SignUpAsync();
        var patientId = await CreatePatientAsync(owner);
        var medication = NewMedication();
        medication["schedule"] = JsonNode.Parse(schedule);
        medication["form"] = form;
        medication["amount"] = amount;
        await AddItemAsync(owner, patientId, "medications", medication);

        var history = await GetAsync(owner, Route(patientId, "plan/history"));

        Assert.Equal(expected, history[0]!["after"]!.GetValue<string>());
    }

    [Fact]
    public async Task C2_4_Vigencia_futura()
    {
        var email = $"{Guid.NewGuid():N}@exemplo.com";
        var (owner, _) = await SignUpAsync(email);
        var patientId = await CreatePatientAsync(owner);
        var item = await AddItemAsync(owner, patientId, "medications", NewMedication());
        var tomorrow = _clock.Now.AddDays(1).ToOffset(TimeSpan.FromHours(-3));
        var changed = NewMedication(strength: "100 mg");

        var saved = await ReadAsync(await PutItemAsync(owner, patientId, "medications", item, changed, tomorrow));

        Assert.Equal("50 mg", saved["strength"]!.GetValue<string>());
        Assert.Equal("100 mg", saved["upcoming"]!["strength"]!.GetValue<string>());
        Assert.Equal(tomorrow, saved["upcoming"]!["effectiveFrom"]!.GetValue<DateTimeOffset>());
        Assert.Equal(2, (await GetAsync(owner, Route(patientId, "plan")))["planVersion"]!.GetValue<int>());

        _clock.Now = tomorrow.ToUniversalTime();
        await SignInAsync(owner, email);
        var current = (await GetAsync(owner, Route(patientId, "plan")))["medications"]![0]!;

        Assert.Equal("100 mg", current["strength"]!.GetValue<string>());
        Assert.Null(current["upcoming"]);
    }

    [Fact]
    public async Task R6_Item_that_has_not_started_is_shown_as_upcoming()
    {
        var (owner, _) = await SignUpAsync();
        var patientId = await CreatePatientAsync(owner);

        var item = await AddItemAsync(
            owner, patientId, "medications", NewMedication(), effectiveFrom: _clock.Now.AddDays(1));

        Assert.Equal(_clock.Now.AddDays(1), item["effectiveFrom"]!.GetValue<DateTimeOffset>());
        Assert.Equal("50 mg", item["upcoming"]!["strength"]!.GetValue<string>());
        await UsingDatabaseAsync(async database =>
        {
            var versions = await database.PlanItemVersions
                .Where(version => version.PlanItemId == item["id"]!.GetValue<Guid>())
                .ToListAsync(Cancellation);
            Assert.Null(PlanRules.InForce(versions, _clock.Now));
            Assert.NotNull(PlanRules.InForce(versions, _clock.Now.AddDays(1)));
        });
    }

    [Fact]
    public async Task R5_A_newer_change_supersedes_what_was_scheduled_from_its_date_on()
    {
        var email = $"{Guid.NewGuid():N}@exemplo.com";
        var (owner, _) = await SignUpAsync(email);
        var patientId = await CreatePatientAsync(owner);
        var item = await AddItemAsync(owner, patientId, "medications", NewMedication());
        item = await ReadAsync(await PutItemAsync(
            owner, patientId, "medications", item, NewMedication(strength: "70 mg"), _clock.Now.AddDays(1)));
        item = await ReadAsync(await PutItemAsync(
            owner, patientId, "medications", item, NewMedication(strength: "90 mg"), _clock.Now.AddDays(3)));
        // Entre as duas: fica a de amanhã e sai a de daqui a três dias.
        item = await ReadAsync(await PutItemAsync(
            owner, patientId, "medications", item, NewMedication(strength: "80 mg"), _clock.Now.AddDays(2)));
        Assert.Equal("70 mg", item["upcoming"]!["strength"]!.GetValue<string>());

        item = await ReadAsync(await PutItemAsync(
            owner, patientId, "medications", item, NewMedication(strength: "100 mg")));

        Assert.Equal("100 mg", item["strength"]!.GetValue<string>());
        Assert.Null(item["upcoming"]);
        _clock.Now += TimeSpan.FromDays(10);
        await SignInAsync(owner, email);
        var current = (await GetAsync(owner, Route(patientId, "plan")))["medications"]![0]!;
        Assert.Equal("100 mg", current["strength"]!.GetValue<string>());
        var history = (await GetAsync(owner, Route(patientId, "plan/history"))).AsArray();
        Assert.Equal(5, history.Count);
        // O "antes" é o que valeria na vigência escolhida.
        Assert.StartsWith("Mudou Losartana 80", history[1]!["what"]!.GetValue<string>());
    }

    [Fact]
    public async Task R4_Effective_date_in_the_past_is_refused_and_a_slightly_late_one_means_now()
    {
        var (owner, _) = await SignUpAsync();
        var patientId = await CreatePatientAsync(owner);
        var item = await AddItemAsync(owner, patientId, "medications", NewMedication());

        await AssertErrorAsync(
            await PutItemAsync(
                owner, patientId, "medications", item, NewMedication(strength: "70 mg"),
                _clock.Now.AddMinutes(-5).AddSeconds(-1)),
            HttpStatusCode.BadRequest, "validation");
        var saved = await ReadAsync(await PutItemAsync(
            owner, patientId, "medications", item, NewMedication(strength: "100 mg"), _clock.Now.AddMinutes(-4)));

        Assert.Equal("100 mg", saved["strength"]!.GetValue<string>());
        Assert.Equal(_clock.Now, saved["effectiveFrom"]!.GetValue<DateTimeOffset>());
    }

    [Theory]
    [InlineData("medications", "schedule", """{"kind": "fixed", "times": ["08:00"]}""")]
    [InlineData("medications", "schedule", """{"kind": "interval", "everyHours": 8, "startsAt": "06:00"}""")]
    [InlineData(
        "medications", "schedule",
        """{"kind": "as_needed", "reason": "Dor", "minIntervalHours": 6, "maxPerDay": 4}""")]
    [InlineData("medications", "days", """{"kind": "every_day"}""")]
    [InlineData("medications", "days", """{"kind": "weekdays", "days": [0, 6]}""")]
    [InlineData("medications", "days", """{"kind": "every_n_days", "every": 3, "from": "2030-01-05"}""")]
    [InlineData("medications", "duration", """{"kind": "period", "until": "2030-02-01"}""")]
    [InlineData("medications", "route", "\"injectable\"")]
    [InlineData("medications", "condition", "\"before_meal\"")]
    [InlineData("routines", "timing", """{"kind": "fixed", "time": "07:30"}""")]
    [InlineData("routines", "timing", """{"kind": "window", "from": "09:00", "to": "10:00"}""")]
    [InlineData("routines", "recurrence", """{"kind": "weekdays", "days": [2]}""")]
    [InlineData(
        "routines", "vitals",
        """
            {"measure": ["pressure", "glucose", "saturation", "temperature", "weight"], "critical": {
            "pressure": {"max": 180, "diastolic": 110}, "glucose": {"min": 54, "max": 300},
            "saturation": {"min": 90}, "temperature": {"max": 37.8}, "weight": {}}}
            """)]
    public async Task Each_variant_survives_the_round_trip_through_the_database(string kind, string field, string value)
    {
        var (owner, _) = await SignUpAsync();
        var patientId = await CreatePatientAsync(owner);
        var input = kind == "medications" ? NewMedication() : NewRoutine("vitals");
        input[field] = JsonNode.Parse(value);
        await AddItemAsync(owner, patientId, kind, input);

        var item = (await GetAsync(owner, Route(patientId, "plan")))[kind]![0]!;

        Assert.True(JsonNode.DeepEquals(JsonNode.Parse(value), item[field]), item.ToJsonString());
    }

    [Theory]
    [InlineData("medications", "name", "\" \"", "input.name")]
    [InlineData("medications", "amount", "0", "input.amount")]
    [InlineData("medications", "schedule", """{"kind": "fixed", "times": []}""", "input.schedule.times")]
    [InlineData("medications", "schedule", """{"kind": "fixed", "times": ["08:00", "08:00"]}""", "input.schedule.times")]
    [InlineData("medications", "schedule", """{"kind": "fixed", "times": ["24:00"]}""", "input.schedule.times")]
    [InlineData("medications", "schedule", """{"kind": "fixed", "times": [null]}""", "input.schedule.times")]
    [InlineData(
        "medications", "schedule", """{"kind": "interval", "everyHours": 0, "startsAt": "06:00"}""",
        "input.schedule.everyHours")]
    [InlineData(
        "medications", "schedule", """{"kind": "interval", "everyHours": 25, "startsAt": "06:00"}""",
        "input.schedule.everyHours")]
    [InlineData(
        "medications", "schedule", """{"kind": "interval", "everyHours": 8, "startsAt": ""}""",
        "input.schedule.startsAt")]
    [InlineData(
        "medications", "schedule", """{"kind": "as_needed", "reason": " ", "minIntervalHours": 6, "maxPerDay": 4}""",
        "input.schedule.reason")]
    [InlineData(
        "medications", "schedule", """{"kind": "as_needed", "reason": "Dor", "minIntervalHours": 0, "maxPerDay": 4}""",
        "input.schedule.minIntervalHours")]
    [InlineData(
        "medications", "schedule",
        """{"kind": "as_needed", "reason": "Dor", "minIntervalHours": 169, "maxPerDay": 4}""",
        "input.schedule.minIntervalHours")]
    [InlineData(
        "medications", "schedule",
        """{"kind": "as_needed", "reason": "Dor", "minIntervalHours": 1e300, "maxPerDay": 4}""",
        "input.schedule.minIntervalHours")]
    [InlineData(
        "medications", "schedule", """{"kind": "as_needed", "reason": "Dor", "minIntervalHours": 6, "maxPerDay": 0}""",
        "input.schedule.maxPerDay")]
    [InlineData("medications", "days", """{"kind": "weekdays", "days": []}""", "input.days")]
    [InlineData("medications", "days", """{"kind": "weekdays", "days": [7]}""", "input.days")]
    [InlineData("medications", "days", """{"kind": "every_n_days", "every": 1, "from": "2030-01-01"}""", "input.days")]
    [InlineData("medications", "duration", """{"kind": "period"}""", null)]
    [InlineData("medications", "schedule", """{"times": ["08:00"]}""", "input.schedule")]
    [InlineData("medications", "schedule", """{"kind": "weekly"}""", null)]
    [InlineData("medications", "notes", "\"a\\u0000\"", null)]
    [InlineData("medications", "lateToleranceMinutes", "-1", "input.lateToleranceMinutes")]
    [InlineData("medications", "duration", "{}", "input.duration")]
    [InlineData("medications", "days", "{}", "input.days")]
    [InlineData("routines", "timing", "{}", "input.timing")]
    [InlineData("routines", "name", "\"\"", "input.name")]
    [InlineData("routines", "timing", """{"kind": "window", "from": "10:00", "to": "10:00"}""", "input.timing")]
    [InlineData("routines", "timing", """{"kind": "fixed", "time": "9h"}""", "input.timing.time")]
    [InlineData("routines", "recurrence", """{"kind": "weekdays", "days": []}""", "input.recurrence")]
    [InlineData("routines", "vitals", "null", "input.vitals")]
    [InlineData("routines", "vitals", """{"measure": [], "critical": {}}""", "input.vitals")]
    [InlineData(
        "routines", "vitals", """{"measure": ["pressure"], "critical": {"pressure": {"max": 180}}}""",
        "input.vitals.critical")]
    [InlineData("routines", "vitals", """{"measure": ["glucose"], "critical": {"glucose": null}}""", "input.vitals.critical")]
    public async Task R9_to_R13_Invalid_item_is_refused(string kind, string field, string value, string? error)
    {
        var (owner, _) = await SignUpAsync();
        var patientId = await CreatePatientAsync(owner);
        var input = kind == "medications" ? NewMedication() : NewRoutine("vitals");
        input[field] = JsonNode.Parse(value);

        var response = await PostItemAsync(owner, patientId, kind, input);

        var problem = await AssertErrorAsync(response, HttpStatusCode.BadRequest, "validation");
        if (error is not null)
        {
            Assert.True(problem.GetProperty("errors").TryGetProperty(error, out _), problem.ToString());
        }

        Assert.Equal(0, (await GetAsync(owner, Route(patientId, "plan")))["planVersion"]!.GetValue<int>());
    }

    [Theory]
    [InlineData("medications", 60)]
    [InlineData("routines", 30)]
    public async Task C3_3_Tolerancia_padrao(string kind, int expected)
    {
        var (owner, _) = await SignUpAsync();
        var patientId = await CreatePatientAsync(owner);
        var input = kind == "medications" ? NewMedication() : NewRoutine("meal");

        var item = await AddItemAsync(owner, patientId, kind, input);

        Assert.Equal(expected, item["lateToleranceMinutes"]!.GetValue<int>());
    }

    [Theory]
    [InlineData("Dipirona", "DIPIRONA sódica", true)]
    [InlineData("dipirona sodica", "Dipirona Sódica", true)]
    [InlineData("Ácido acetilsalicílico", "acido ACETILSALICILICO infantil", true)]
    [InlineData("AAS", "Aasolon", false)]
    [InlineData("Dipirona", "Novalgina", false)]
    public async Task C2_9_Alergia_avisa_e_confirma(string allergy, string name, bool matches)
    {
        var (owner, _) = await SignUpAsync();
        var patientId = await CreatePatientAsync(owner);
        await SetAllergyAsync(owner, patientId, allergy);
        var medication = NewMedication(name);

        var response = await PostItemAsync(owner, patientId, "medications", medication);

        if (!matches)
        {
            Assert.Equal(HttpStatusCode.Created, response.StatusCode);
            return;
        }

        var problem = await AssertErrorAsync(response, HttpStatusCode.Conflict, "allergy_match");
        Assert.Equal(allergy, problem.GetProperty("allergy").GetString());
        Assert.Empty((await GetAsync(owner, Route(patientId, "plan")))["medications"]!.AsArray());
        await AddItemAsync(owner, patientId, "medications", medication, confirmAllergy: true);
    }

    [Fact]
    public async Task C2_9_Alergia_e_conferida_quando_o_nome_muda()
    {
        var (owner, _) = await SignUpAsync();
        var patientId = await CreatePatientAsync(owner);
        await SetAllergyAsync(owner, patientId, "Dipirona");
        var item = await AddItemAsync(owner, patientId, "medications", NewMedication());

        await AssertErrorAsync(
            await PutItemAsync(owner, patientId, "medications", item, NewMedication("Dipirona")),
            HttpStatusCode.Conflict, "allergy_match");
        item = await ReadAsync(await PutItemAsync(
            owner, patientId, "medications", item, NewMedication("Dipirona"), confirmAllergy: true));
        // Mudar outra coisa não pergunta de novo.
        await ReadAsync(await PutItemAsync(
            owner, patientId, "medications", item, NewMedication("Dipirona", "1 g")));
    }

    [Theory]
    [InlineData("medications")]
    [InlineData("routines")]
    public async Task R16_Delete_only_within_24_hours(string kind)
    {
        var email = $"{Guid.NewGuid():N}@exemplo.com";
        var (owner, _) = await SignUpAsync(email);
        var patientId = await CreatePatientAsync(owner);
        var input = kind == "medications" ? NewMedication() : NewRoutine("meal");
        var early = await AddItemAsync(owner, patientId, kind, input);
        var late = await AddItemAsync(owner, patientId, kind, input.DeepClone().AsObject());

        _clock.Now += TimeSpan.FromHours(24) - TimeSpan.FromSeconds(1);
        await SignInAsync(owner, email);
        Assert.Equal(HttpStatusCode.NoContent, (await DeleteItemAsync(owner, patientId, kind, early)).StatusCode);
        _clock.Now += TimeSpan.FromSeconds(1);

        await AssertErrorAsync(
            await DeleteItemAsync(owner, patientId, kind, late), HttpStatusCode.Conflict, "delete_window_expired");
        await AssertErrorAsync(
            await SuspendAsync(owner, patientId, kind, early, "Motivo"), HttpStatusCode.NotFound, "not_found");
        var plan = await GetAsync(owner, Route(patientId, "plan"));
        Assert.Equal(late["id"]!.ToJsonString(), Assert.Single(plan[kind]!.AsArray())!["id"]!.ToJsonString());
        Assert.Equal(3, plan["planVersion"]!.GetValue<int>());
        Assert.Equal(3, (await GetAsync(owner, Route(patientId, "plan/history"))).AsArray().Count);
    }

    [Fact]
    public async Task R15_Suspension_rules_and_editing_keeps_the_item_suspended()
    {
        var (owner, _) = await SignUpAsync();
        var patientId = await CreatePatientAsync(owner);
        var item = await AddItemAsync(owner, patientId, "medications", NewMedication());

        await AssertErrorAsync(
            await ReactivateAsync(owner, patientId, "medications", item), HttpStatusCode.Conflict, "not_suspended");
        await AssertErrorAsync(
            await SuspendAsync(owner, patientId, "medications", item, " "), HttpStatusCode.BadRequest, "validation");
        item = await ReadAsync(await SuspendAsync(owner, patientId, "medications", item, "Trocada"));
        await AssertErrorAsync(
            await SuspendAsync(owner, patientId, "medications", item, "Trocada"),
            HttpStatusCode.Conflict, "already_suspended");
        var edited = await ReadAsync(await PutItemAsync(
            owner, patientId, "medications", item, NewMedication(strength: "100 mg")));

        Assert.Equal("suspended", edited["status"]!.GetValue<string>());
        Assert.Equal("Trocada", edited["suspendedReason"]!.GetValue<string>());
    }

    [Theory]
    [InlineData(false, "suspended")]
    [InlineData(true, "active")]
    public async Task R5_Repeating_the_status_cancels_the_scheduled_status_change(bool reactivate, string status)
    {
        var (owner, _) = await SignUpAsync();
        var patientId = await CreatePatientAsync(owner);
        var item = await AddItemAsync(owner, patientId, "medications", NewMedication());
        var tomorrow = _clock.Now.AddDays(1);
        Task<HttpResponseMessage> ChangeAsync(DateTimeOffset? effectiveFrom = null) => reactivate
            ? ReactivateAsync(owner, patientId, "medications", item, effectiveFrom)
            : SuspendAsync(owner, patientId, "medications", item, "Motivo", effectiveFrom);
        item = await ReadAsync(reactivate
            ? await SuspendAsync(owner, patientId, "medications", item, "Motivo", tomorrow)
            : await SuspendAsync(owner, patientId, "medications", item, "Motivo"));
        if (!reactivate)
        {
            item = await ReadAsync(await ReactivateAsync(owner, patientId, "medications", item, tomorrow));
        }

        item = await ReadAsync(await ChangeAsync());

        Assert.Equal(status, item["status"]!.GetValue<string>());
        Assert.Null(item["upcoming"]);
        // Uma edição agendada não é mudança de situação: repetir continua recusado.
        item = await ReadAsync(await PutItemAsync(
            owner, patientId, "medications", item, NewMedication(strength: "100 mg"), tomorrow));
        await AssertErrorAsync(
            await ChangeAsync(), HttpStatusCode.Conflict, reactivate ? "not_suspended" : "already_suspended");
    }

    [Theory]
    [InlineData("medications")]
    [InlineData("routines")]
    public async Task Null_input_is_refused(string kind)
    {
        var (owner, _) = await SignUpAsync();
        var patientId = await CreatePatientAsync(owner);
        var input = kind == "medications" ? NewMedication() : NewRoutine("meal");
        var item = await AddItemAsync(owner, patientId, kind, input);

        foreach (var response in new[]
        {
            await PostItemAsync(owner, patientId, kind, null),
            await PutItemAsync(owner, patientId, kind, item, null),
        })
        {
            var problem = await AssertErrorAsync(response, HttpStatusCode.BadRequest, "validation");
            Assert.Equal("Confira os dados enviados.", problem.GetProperty("detail").GetString());
        }
    }

    [Theory]
    [InlineData("medications")]
    [InlineData("routines")]
    public async Task C2_2_Item_of_another_patient_is_not_found(string kind)
    {
        var (owner, _) = await SignUpAsync();
        var patientId = await CreatePatientAsync(owner);
        var otherId = await CreatePatientAsync(owner);
        var input = kind == "medications" ? NewMedication() : NewRoutine("meal");
        var item = await AddItemAsync(owner, otherId, kind, input);

        await AssertItemNotFoundAsync(owner, patientId, kind, item, input);
    }

    [Theory]
    [InlineData("medications", "routines")]
    [InlineData("routines", "medications")]
    public async Task Item_on_the_route_of_the_other_kind_is_not_found(string kind, string route)
    {
        var (owner, _) = await SignUpAsync();
        var patientId = await CreatePatientAsync(owner);
        JsonObject Input(string of) => of == "medications" ? NewMedication() : NewRoutine("meal");
        var item = await AddItemAsync(owner, patientId, kind, Input(kind));

        await AssertItemNotFoundAsync(owner, patientId, route, item, Input(route));
    }

    [Fact]
    public async Task C2_2_Contact_of_another_patient_is_not_found()
    {
        var (owner, _) = await SignUpAsync();
        var patientId = await CreatePatientAsync(owner);
        var otherId = await CreatePatientAsync(owner);
        var contact = await ReadAsync(await owner.PostAsJsonAsync(
            Route(otherId, "contacts"), NewContact(), Cancellation));

        foreach (var response in new[]
        {
            await PutContactAsync(owner, patientId, contact, NewContact()),
            await owner.DeleteAsync(
                $"{Route(patientId, "contacts")}/{contact["id"]}?version={contact["version"]}", Cancellation),
        })
        {
            await AssertErrorAsync(response, HttpStatusCode.NotFound, "not_found");
        }
    }

    [Fact]
    public async Task Stale_item_version_responds_conflict_with_the_current_item()
    {
        var (owner, _) = await SignUpAsync();
        var patientId = await CreatePatientAsync(owner);
        var item = await AddItemAsync(owner, patientId, "medications", NewMedication());
        await ReadAsync(await PutItemAsync(
            owner, patientId, "medications", item, NewMedication(strength: "100 mg")));

        foreach (var response in new[]
        {
            await PutItemAsync(owner, patientId, "medications", item, NewMedication(strength: "70 mg")),
            await SuspendAsync(owner, patientId, "medications", item, "Motivo"),
            await DeleteItemAsync(owner, patientId, "medications", item),
        })
        {
            var problem = await AssertErrorAsync(response, HttpStatusCode.Conflict, "conflict");
            Assert.Equal("100 mg", problem.GetProperty("current").GetProperty("strength").GetString());
        }
    }

    [Fact]
    public async Task Two_item_edits_of_the_same_version_at_once_save_only_one()
    {
        var (owner, _) = await SignUpAsync();
        var patientId = await CreatePatientAsync(owner);
        var item = await AddItemAsync(owner, patientId, "medications", NewMedication());

        var responses = await Task.WhenAll(
            PutItemAsync(owner, patientId, "medications", item, NewMedication(strength: "70 mg")),
            PutItemAsync(owner, patientId, "medications", item, NewMedication(strength: "90 mg")));

        Assert.Equal(
            [HttpStatusCode.OK, HttpStatusCode.Conflict], responses.Select(response => response.StatusCode).Order());
    }

    [Fact]
    public async Task Saving_without_changes_creates_no_history()
    {
        var (owner, _) = await SignUpAsync();
        var patientId = await CreatePatientAsync(owner);
        var item = await AddItemAsync(owner, patientId, "routines", NewRoutine("vitals"));

        var saved = await ReadAsync(await PutItemAsync(owner, patientId, "routines", item, NewRoutine("vitals")));

        Assert.True(JsonNode.DeepEquals(item, saved), saved.ToJsonString());
        Assert.Single((await GetAsync(owner, Route(patientId, "plan/history"))).AsArray());
    }

    [Fact]
    public async Task R14_Interval_keeps_its_anchor_date_until_the_schedule_changes()
    {
        var email = $"{Guid.NewGuid():N}@exemplo.com";
        var (owner, _) = await SignUpAsync(email);
        var patientId = await CreatePatientAsync(owner);
        var medication = NewMedication();
        medication["schedule"] = JsonNode.Parse("""{"kind": "interval", "everyHours": 8, "startsAt": "06:00"}""");
        var item = await AddItemAsync(owner, patientId, "medications", medication);

        _clock.Now += TimeSpan.FromDays(2);
        await SignInAsync(owner, email);
        medication["strength"] = "100 mg";
        item = await ReadAsync(await PutItemAsync(owner, patientId, "medications", item, medication));
        item = await ReadAsync(await SuspendAsync(owner, patientId, "medications", item, "Motivo"));
        item = await ReadAsync(await ReactivateAsync(owner, patientId, "medications", item));
        medication["schedule"]!["everyHours"] = 12;
        await ReadAsync(await PutItemAsync(owner, patientId, "medications", item, medication));

        await UsingDatabaseAsync(async database => Assert.Equal(
            // 02:00 UTC ainda é o dia anterior em São Paulo.
            [new(2030, 1, 1), new(2030, 1, 1), new(2030, 1, 1), new(2030, 1, 1), new DateOnly(2030, 1, 3)],
            await database.PlanItemVersions
                .Where(version => version.PlanItemId == item["id"]!.GetValue<Guid>())
                .OrderBy(version => version.PlanVersion)
                .Select(version => version.AnchorDate!.Value)
                .ToListAsync(Cancellation)));
    }

    [Fact]
    public async Task C1_5_Sem_consentimento_o_plano_so_e_lido_e_os_contatos_continuam()
    {
        var (owner, _) = await SignUpAsync();
        var patientId = await CreatePatientAsync(owner);
        var item = await AddItemAsync(owner, patientId, "medications", NewMedication());
        await owner.PostAsync($"{Route(patientId, "consent")}/revoke", null, Cancellation);

        foreach (var response in new[]
        {
            await PostItemAsync(owner, patientId, "medications", NewMedication()),
            await PostItemAsync(owner, patientId, "routines", NewRoutine("meal")),
            await PutItemAsync(owner, patientId, "medications", item, NewMedication(strength: "100 mg")),
            await SuspendAsync(owner, patientId, "medications", item, "Motivo"),
            await ReactivateAsync(owner, patientId, "medications", item),
            await DeleteItemAsync(owner, patientId, "medications", item),
        })
        {
            await AssertErrorAsync(response, HttpStatusCode.Conflict, "consent_required");
        }

        var contact = await ReadAsync(await owner.PostAsJsonAsync(
            Route(patientId, "contacts"), NewContact(), Cancellation));
        await ReadAsync(await PutContactAsync(owner, patientId, contact, NewContact()));
        var deleted = await owner.DeleteAsync(
            $"{Route(patientId, "contacts")}/{contact["id"]}?version={contact["version"]}", Cancellation);
        Assert.Equal(HttpStatusCode.NoContent, deleted.StatusCode);
        Assert.Single((await GetAsync(owner, Route(patientId, "plan")))["medications"]!.AsArray());
    }

    [Fact]
    public async Task Contacts_are_edited_with_their_version_and_audited_without_changing_the_plan()
    {
        var (owner, _) = await SignUpAsync();
        var patientId = await CreatePatientAsync(owner);
        var contact = await ReadAsync(await owner.PostAsJsonAsync(
            Route(patientId, "contacts"), NewContact(), Cancellation));
        var changes = NewContact();
        changes["name"] = "Farmácia Nova";

        var changed = await ReadAsync(await PutContactAsync(owner, patientId, contact, changes));
        var stale = await PutContactAsync(owner, patientId, contact, NewContact());
        var invalid = await owner.PostAsJsonAsync(
            Route(patientId, "contacts"), new { kind = "doctor", name = " ", phone = "1" }, Cancellation);

        var problem = await AssertErrorAsync(stale, HttpStatusCode.Conflict, "conflict");
        Assert.Equal("Farmácia Nova", problem.GetProperty("current").GetProperty("name").GetString());
        await AssertErrorAsync(invalid, HttpStatusCode.BadRequest, "validation");
        var plan = await GetAsync(owner, Route(patientId, "plan"));
        Assert.Equal(0, plan["planVersion"]!.GetValue<int>());
        Assert.Equal(changed.ToJsonString(), Assert.Single(plan["contacts"]!.AsArray())!.ToJsonString());
        Assert.Equal("health_plan", changed["kind"]!.GetValue<string>());
        var deleted = await owner.DeleteAsync(
            $"{Route(patientId, "contacts")}/{changed["id"]}?version={changed["version"]}", Cancellation);
        Assert.Equal(HttpStatusCode.NoContent, deleted.StatusCode);
        await UsingDatabaseAsync(async database => Assert.Equal(
            ["create", "delete", "update"],
            await database.AuditEntries
                .Where(entry => entry.PatientId == patientId && entry.EntityType == nameof(Contact))
                .Select(entry => entry.Action)
                .Order()
                .ToListAsync(Cancellation)));
    }

    [Fact]
    public async Task Care_notes_are_read_with_the_plan()
    {
        var (owner, _) = await SignUpAsync();
        var patientId = await CreatePatientAsync(owner);
        await AddCareNoteAsync(patientId);

        var note = Assert.Single((await GetAsync(owner, Route(patientId, "plan")))["notes"]!.AsArray())!;

        Assert.Equal("protocol", note["kind"]!.GetValue<string>());
    }

    [Fact]
    public async Task History_is_paged_from_newest_to_oldest()
    {
        var (owner, _) = await SignUpAsync();
        var patientId = await CreatePatientAsync(owner);
        for (var index = 0; index < 51; index++)
        {
            await AddItemAsync(owner, patientId, "routines", NewRoutine("meal"));
        }

        var first = (await GetAsync(owner, Route(patientId, "plan/history"))).AsArray();
        var second = (await GetAsync(owner, $"{Route(patientId, "plan/history")}?cursor={first[^1]!["id"]}"))
            .AsArray();

        Assert.Equal(50, first.Count);
        Assert.Single(second);
    }

    [Fact]
    public async Task D7_Profile_meals_come_from_the_meal_routines_in_force()
    {
        var (owner, _) = await SignUpAsync();
        var patientId = await CreatePatientAsync(owner);
        foreach (var time in new[] { "19:30", "07:30", "12:00" })
        {
            var meal = NewRoutine("meal");
            meal["timing"]!["time"] = time;
            await AddItemAsync(owner, patientId, "routines", meal);
        }

        await AddItemAsync(owner, patientId, "routines", NewRoutine("bath"));
        var suspended = await AddItemAsync(owner, patientId, "routines", NewRoutine("meal"));
        await ReadAsync(await SuspendAsync(owner, patientId, "routines", suspended, "Motivo"));
        await AddItemAsync(owner, patientId, "routines", NewRoutine("meal"), effectiveFrom: _clock.Now.AddDays(1));

        var profile = await GetAsync(owner, Route(patientId, "profile"));

        Assert.Equal("07:30, 12:00 e 19:30", profile["routine"]!["meals"]!.GetValue<string>());
    }

    [Fact]
    public async Task R23_Export_and_purge_include_the_plan_and_contacts()
    {
        var email = $"{Guid.NewGuid():N}@exemplo.com";
        var (owner, _) = await SignUpAsync(email);
        var patientId = await CreatePatientAsync(owner);
        var item = await AddItemAsync(owner, patientId, "medications", NewMedication());
        await ReadAsync(await PutItemAsync(
            owner, patientId, "medications", item, NewMedication(strength: "100 mg")));
        await DeleteItemAsync(
            owner, patientId, "medications", (await GetAsync(owner, Route(patientId, "plan")))["medications"]![0]!);
        await ReadAsync(await owner.PostAsJsonAsync(Route(patientId, "contacts"), NewContact(), Cancellation));
        await AddItemAsync(owner, patientId, "routines", NewRoutine("meal"));

        var plan = (await GetAsync(owner, Route(patientId, "export")))["plan"]!;

        var items = plan["items"]!.AsArray();
        Assert.Equal(2, items.Count);
        var routine = Assert.Single(items, entry => entry!["kind"]!.GetValue<string>() == "routine")!;
        Assert.Equal("Rotina", Assert.Single(routine["versions"]!.AsArray())!["data"]!["name"]!.GetValue<string>());
        var exported = Assert.Single(items, entry => entry!["kind"]!.GetValue<string>() == "medication")!;
        Assert.NotNull(exported["deletedAt"]);
        var versions = exported["versions"]!.AsArray();
        Assert.Equal(3, versions.Count);
        Assert.Equal("100 mg", versions[1]!["data"]!["strength"]!.GetValue<string>());
        Assert.Equal("Carla", versions[1]!["by"]!.GetValue<string>());
        var contact = Assert.Single(plan["contacts"]!.AsArray())!;
        Assert.Equal("Farmácia", contact["name"]!.GetValue<string>());
        Assert.Equal("(11) 3333-4455", contact["phone"]!.GetValue<string>());

        await ReadAsync(await RequestDeletionAsync(owner, patientId));
        _clock.Now += TimeSpan.FromDays(7);
        await RunJobsAsync();

        await UsingDatabaseAsync(async database =>
        {
            var itemId = item["id"]!.GetValue<Guid>();
            Assert.False(await database.PlanItems.AnyAsync(entity => entity.PatientId == patientId, Cancellation));
            Assert.False(await database.PlanItemVersions.AnyAsync(entity => entity.PlanItemId == itemId, Cancellation));
            Assert.False(await database.Contacts.AnyAsync(entity => entity.PatientId == patientId, Cancellation));
        });
    }

    private async Task AssertOnlyReadsPlanAsync(Role role)
    {
        var (owner, _) = await SignUpAsync();
        var patientId = await CreatePatientAsync(owner);
        await AddItemAsync(owner, patientId, "medications", NewMedication());
        await ReadAsync(await owner.PostAsJsonAsync(Route(patientId, "contacts"), NewContact(), Cancellation));
        var (client, userId) = await SignUpAsync();
        await AddMemberAsync(userId, patientId, role);

        var plan = await GetAsync(client, Route(patientId, "plan"));

        Assert.Single(plan["medications"]!.AsArray());
        Assert.Single(plan["contacts"]!.AsArray());
        foreach (var request in PlanRequests(patientId))
        {
            await AssertErrorAsync(
                await client.SendAsync(request, Cancellation), HttpStatusCode.Forbidden, "forbidden");
        }
    }

    private static async Task AssertItemNotFoundAsync(
        HttpClient client, Guid patientId, string kind, JsonNode item, JsonObject input)
    {
        foreach (var response in new[]
        {
            await PutItemAsync(client, patientId, kind, item, input),
            await SuspendAsync(client, patientId, kind, item, "Motivo"),
            await ReactivateAsync(client, patientId, kind, item),
            await DeleteItemAsync(client, patientId, kind, item),
        })
        {
            await AssertErrorAsync(response, HttpStatusCode.NotFound, "not_found");
        }
    }

    /// <summary>O histórico e todas as escritas do plano e dos contatos.</summary>
    private static List<HttpRequestMessage> PlanRequests(Guid patientId)
    {
        List<HttpRequestMessage> requests =
        [
            new(HttpMethod.Get, Route(patientId, "plan/history")),
            new(HttpMethod.Post, Route(patientId, "contacts")) { Content = JsonContent.Create(NewContact()) },
            new(HttpMethod.Put, Route(patientId, $"contacts/{Guid.NewGuid()}"))
            {
                Content = JsonContent.Create(new { kind = "doctor", name = "A", phone = "1", version = 1 }),
            },
            new(HttpMethod.Delete, Route(patientId, $"contacts/{Guid.NewGuid()}?version=1")),
        ];
        foreach (var (kind, input) in new[] { ("medications", NewMedication()), ("routines", NewRoutine("meal")) })
        {
            var items = Route(patientId, $"plan/{kind}");
            var item = $"{items}/{Guid.NewGuid()}";
            requests.AddRange(
            [
                new(HttpMethod.Post, items) { Content = JsonContent.Create(new { input }) },
                new(HttpMethod.Put, item) { Content = JsonContent.Create(new { input, version = 1 }) },
                new(HttpMethod.Post, $"{item}/suspend")
                {
                    Content = JsonContent.Create(new { reason = "Motivo", version = 1 }),
                },
                new(HttpMethod.Post, $"{item}/reactivate") { Content = JsonContent.Create(new { version = 1 }) },
                new(HttpMethod.Delete, $"{item}?version=1"),
            ]);
        }

        return requests;
    }

    private static JsonObject NewMedication(string name = "Losartana", string strength = "50 mg")
    {
        var medication = JsonNode.Parse("""
            {
              "form": "tablet",
              "amount": 1,
              "route": "oral",
              "schedule": {"kind": "fixed", "times": ["20:00", "08:00"]},
              "days": {"kind": "every_day"},
              "condition": "after_meal",
              "duration": {"kind": "continuous"}
            }
            """)!.AsObject();
        medication["name"] = name;
        medication["strength"] = strength;
        return medication;
    }

    private static JsonObject NewRoutine(string type)
    {
        var routine = JsonNode.Parse("""
            {"name": "Rotina", "timing": {"kind": "fixed", "time": "08:00"}, "recurrence": {"kind": "every_day"}}
            """)!.AsObject();
        routine["type"] = type;
        if (type == "vitals")
        {
            routine["vitals"] = JsonNode.Parse("""
                {"measure": ["pressure"], "critical": {"pressure": {"max": 180, "diastolic": 110}}}
                """);
        }

        return routine;
    }

    private static JsonObject NewContact() =>
        new() { ["kind"] = "health_plan", ["name"] = "Farmácia", ["phone"] = "(11) 3333-4455" };

    private static Task<HttpResponseMessage> PostItemAsync(
        HttpClient client, Guid patientId, string kind, JsonObject? input, DateTimeOffset? effectiveFrom = null,
        bool confirmAllergy = false) =>
        client.PostAsJsonAsync(
            Route(patientId, $"plan/{kind}"), new { input, effectiveFrom, confirmAllergy }, Cancellation);

    private static async Task<JsonNode> AddItemAsync(
        HttpClient client, Guid patientId, string kind, JsonObject input, DateTimeOffset? effectiveFrom = null,
        bool confirmAllergy = false) =>
        await ReadAsync(await PostItemAsync(client, patientId, kind, input, effectiveFrom, confirmAllergy));

    private static Task<HttpResponseMessage> PutItemAsync(
        HttpClient client, Guid patientId, string kind, JsonNode item, JsonObject? input,
        DateTimeOffset? effectiveFrom = null, bool confirmAllergy = false) =>
        client.PutAsJsonAsync(
            ItemRoute(patientId, kind, item),
            new { input, version = item["version"]!.GetValue<uint>(), effectiveFrom, confirmAllergy }, Cancellation);

    private static Task<HttpResponseMessage> SuspendAsync(
        HttpClient client, Guid patientId, string kind, JsonNode item, string reason,
        DateTimeOffset? effectiveFrom = null) =>
        client.PostAsJsonAsync(
            $"{ItemRoute(patientId, kind, item)}/suspend",
            new { reason, version = item["version"]!.GetValue<uint>(), effectiveFrom }, Cancellation);

    private static Task<HttpResponseMessage> ReactivateAsync(
        HttpClient client, Guid patientId, string kind, JsonNode item, DateTimeOffset? effectiveFrom = null) =>
        client.PostAsJsonAsync(
            $"{ItemRoute(patientId, kind, item)}/reactivate",
            new { version = item["version"]!.GetValue<uint>(), effectiveFrom }, Cancellation);

    private static Task<HttpResponseMessage> DeleteItemAsync(
        HttpClient client, Guid patientId, string kind, JsonNode item) =>
        client.DeleteAsync($"{ItemRoute(patientId, kind, item)}?version={item["version"]}", Cancellation);

    private static string ItemRoute(Guid patientId, string kind, JsonNode item) =>
        Route(patientId, $"plan/{kind}/{item["id"]}");

    private static Task<HttpResponseMessage> PutContactAsync(
        HttpClient client, Guid patientId, JsonNode contact, JsonObject changes)
    {
        changes["version"] = contact["version"]!.GetValue<uint>();
        return client.PutAsJsonAsync(Route(patientId, $"contacts/{contact["id"]}"), changes, Cancellation);
    }

    private Task AddCareNoteAsync(Guid patientId) =>
        UsingDatabaseAsync(async database =>
        {
            database.Add(new CareNote
            {
                PatientId = patientId,
                Kind = CareNoteKind.Protocol,
                Title = "Ela cair",
                Text = "Não levantar na hora.",
            });
            await database.SaveChangesAsync(Cancellation);
        });

    private static async Task SetAllergyAsync(HttpClient client, Guid patientId, string allergy)
    {
        var version = (await GetAsync(client, Route(patientId, "profile")))["version"]!;
        var changes = new JsonObject { ["allergies"] = new JsonArray(allergy) };
        await ReadAsync(await PatchProfileAsync(client, patientId, version, changes.ToJsonString()));
    }
}
