using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using Zelar.Api.Common;
using Zelar.Api.Modules.Inbox;
using Zelar.Api.Modules.Patients;
using Zelar.Api.Modules.Records;
using Zelar.Api.Modules.Team;

namespace Zelar.Tests;

/// <summary>As ferramentas de consulta: o que cada uma devolve ao modelo, para quem, e a fonte na resposta.</summary>
public sealed partial class PatientTests
{
    private const string Today = """{"date": "2030-01-01"}""";
    private const string Month = """{"from": "2030-01-01", "to": "2030-01-31"}""";
    private const string AllRecords = """{"from": "2029-12-31", "to": "2030-01-01", "types": []}""";

    private sealed record ToolRun(JsonNode Reply, string Result, bool IsError)
    {
        public JsonNode Json => JsonNode.Parse(Result)!;
    }

    [Theory]
    [InlineData("get_day_tasks", """{"date": "2030-01-02"}""", "Losartana", "/tarefas")]
    [InlineData("get_records", AllRecords, "joelho", "/tarefas")]
    [InlineData("get_plan", "{}", "Losartana", "/plano")]
    [InlineData("get_patient_summary", "{}", "Diabetes", "/ficha")]
    [InlineData("get_schedule", Month, "2030-01-03 08:00", "/escala")]
    [InlineData("get_pending_items", "{}", "items", "/caixa-de-entrada")]
    [InlineData("get_latest_handoff", "{}", "latest", "/passagem-de-turno")]
    public async Task C8_1_Consulta_devolve_so_o_paciente_da_rota_com_a_fonte(
        string tool, string input, string expected, string source)
    {
        var team = await TeamAsync();
        await FillAsync(team.Owner, team.PatientId, team.CaregiverId, "joelho", "Losartana", "Diabetes");
        var (other, _) = await SignUpAsync();
        var otherId = await CreatePatientAsync(other);
        var (_, otherCaregiverId) = await AddNewMemberAsync(otherId, Role.Caregiver);
        await FillAsync(other, otherId, otherCaregiverId, "cotovelo", "Metformina", "Asma");

        var run = await RunToolAsync(team.Owner, team.PatientId, tool, input);

        Assert.False(run.IsError, run.Result);
        Assert.Contains(expected, run.Result);
        foreach (var leaked in new[] { "cotovelo", "Metformina", "Asma", otherCaregiverId.ToString() })
        {
            Assert.DoesNotContain(leaked, run.Result);
        }

        Assert.Equal(source, Text(run.Reply["action"]!["source"]!, "to"));
        Assert.StartsWith("Consultou: ", Text(run.Reply["action"]!, "summary"));
    }

    [Fact]
    public async Task C8_9_Nenhuma_consulta_leva_contato_endereco_plano_de_saude_ou_foto()
    {
        var team = await TeamAsync();
        await FillAsync(team.Owner, team.PatientId, team.CaregiverId, "joelho", "Losartana", "Diabetes");
        await ReadAsync(await team.Owner.PostAsJsonAsync(
            Route(team.PatientId, "contacts"), NewContact(), Cancellation));
        var profile = await GetAsync(team.Owner, Route(team.PatientId, "profile"));
        await ReadAsync(await PatchProfileAsync(
            team.Owner, team.PatientId, profile["version"]!,
            """{"healthPlan": {"name": "Saúde Total", "number": "998877"}}"""));

        // Dois responsáveis, para não esbarrar no limite diário dos testes.
        var (second, _) = await AddNewMemberAsync(team.PatientId, Role.Responsible);

        foreach (var (client, tool, input) in new[]
        {
            (team.Owner, "get_day_tasks", Today), (team.Owner, "get_records", AllRecords),
            (team.Owner, "get_plan", "{}"), (team.Owner, "get_patient_summary", "{}"),
            (second, "get_schedule", Month), (second, "get_pending_items", "{}"),
            (second, "get_latest_handoff", "{}"),
        })
        {
            var run = await RunToolAsync(client, team.PatientId, tool, input);

            Assert.False(run.IsError, run.Result);
            foreach (var hidden in new[]
            {
                "Flores", "11912345678", "3333-4455", "@exemplo.com", "Saúde Total", "998877", "photo",
            })
            {
                Assert.DoesNotContain(hidden, run.Result);
            }
        }
    }

    [Fact]
    public async Task C5_5_Cuidador_nao_ve_nomes()
    {
        var team = await TeamAsync();
        var (_, joanaId) = await AddNewMemberAsync(team.PatientId, Role.Caregiver);
        await RenameAsync(joanaId, "Joana Prado");
        await ScheduleAsync(team.Owner, team.PatientId, NewShift(team.CaregiverId, Local(3, 8), Local(3, 12)));
        await ScheduleAsync(team.Owner, team.PatientId, NewShift(joanaId, Local(3, 14), Local(3, 18)));

        var own = await RunToolAsync(team.Caregiver, team.PatientId, "get_schedule", Month);
        var full = await RunToolAsync(team.Family, team.PatientId, "get_schedule", Month);

        var shift = Assert.Single(own.Json["myShifts"]!.AsArray())!;
        Assert.Equal("2030-01-03 08:00", Text(shift, "start"));
        foreach (var hidden in new[] { "Joana", "Carla", "members", "caregiver" })
        {
            Assert.DoesNotContain(hidden, own.Result);
        }

        Assert.Equal(2, full.Json["shifts"]!.AsArray().Count);
        Assert.Contains("Joana", full.Result);
        Assert.DoesNotContain("Prado", full.Result);
        Assert.Contains(full.Json["members"]!.AsArray(), member => member!["id"]!.GetValue<Guid>() == joanaId);
    }

    [Fact]
    public async Task C5_10_Passagem_pela_consulta_segue_quem_pode_ver()
    {
        var care = await CareAsync();
        var (family, _) = await AddNewMemberAsync(care.PatientId, Role.Family);
        await ReadAsync(await EndAsync(care, NewEnd(note: "Reclamou do joelho")));
        await ReadAsync(await StartShiftAsync(care.Next, care.PatientId, NewStart()));

        var onShift = await RunToolAsync(care.Next, care.PatientId, "get_latest_handoff", "{}");
        var refused = await RunToolAsync(family, care.PatientId, "get_latest_handoff", "{}");

        var latest = Assert.Single(onShift.Json["latest"]!.AsArray())!;
        Assert.Equal("Reclamou do joelho", Text(latest, "note"));
        Assert.Null(latest["originalSummary"]);
        Assert.True(refused.IsError);
        Assert.Equal("Esta tela é para quem cuida e para o responsável.", refused.Result);
        Assert.Null(refused.Reply["action"]);
    }

    [Fact]
    public async Task Pendencias_sao_so_as_de_quem_fala()
    {
        var team = await TeamAsync();
        await ReadAsync(await team.Caregiver.PostAsJsonAsync(
            Route(team.PatientId, "questions"), NewQuestion(), Cancellation));

        var owner = await RunToolAsync(team.Owner, team.PatientId, "get_pending_items", "{}");
        var family = await RunToolAsync(team.Family, team.PatientId, "get_pending_items", "{}");

        Assert.NotEmpty(owner.Json["items"]!.AsArray());
        Assert.Empty(family.Json["items"]!.AsArray());
    }

    [Fact]
    public async Task Registros_saem_por_tipo_com_autor_e_hora_local()
    {
        var team = await TeamAsync();
        await ReadAsync(await PostRecordAsync(team.Caregiver, team.PatientId, NewRecord()));
        await ReadAsync(await PostRecordAsync(team.Caregiver, team.PatientId, NewRecord("incident")));

        var run = await RunToolAsync(
            team.Family, team.PatientId, "get_records",
            """{"from": "2030-01-01", "to": "2030-01-01", "types": ["incident"]}""");

        var record = Assert.Single(run.Json["records"]!.AsArray())!;
        Assert.Equal(("Carla", "2030-01-01 23:00"), (Text(record, "by"), Text(record, "at")));
        Assert.Equal("Queda", Text(record["data"]!, "description"));
        Assert.Equal(0, run.Json["omitted"]!.GetValue<int>());
    }

    [Theory]
    [InlineData("get_records", """{"from": "2030-01-01", "to": "2030-02-01", "types": []}""", "31 dias")]
    [InlineData("get_records", """{"from": "2030-01-02", "to": "2030-01-01", "types": []}""", "31 dias")]
    [InlineData("get_records", """{"from": "2030-01-01", "to": "2030-01-01", "types": ["x"]}""", "Confira")]
    [InlineData("get_records", """{"from": "2030-01-01", "to": "2030-01-01", "types": ["999"]}""", "Confira")]
    [InlineData("get_records", """{"from": "2030-01-01", "to": "2030-01-01", "types": ["meal,bath"]}""", "Confira")]
    [InlineData("get_schedule", """{"from": "ontem", "to": "2030-01-01"}""", "data")]
    [InlineData("get_day_tasks", """{"date": ""}""", "data")]
    [InlineData("ask_choice", """{"question": "Qual?", "options": ["só uma"]}""", "opções")]
    public async Task Parametro_invalido_volta_como_erro_da_ferramenta(string tool, string input, string message)
    {
        var team = await TeamAsync();

        var run = await RunToolAsync(team.Owner, team.PatientId, tool, input);

        Assert.True(run.IsError);
        Assert.Contains(message, run.Result);
    }

    [Fact]
    public async Task Pergunta_ou_opcao_longa_demais_volta_como_erro()
    {
        var team = await TeamAsync();
        var (question, option) = (new string('p', 301), new string('o', 101));

        foreach (var input in new object[]
        {
            new { question, options = new[] { "um", "dois" } },
            new { question = "Qual?", options = new[] { "um", option } },
        })
        {
            var run = await RunToolAsync(
                team.Owner, team.PatientId, "ask_choice", JsonSerializer.Serialize(input));

            Assert.True(run.IsError);
            Assert.Null(run.Reply["kind"]);
        }
    }

    [Fact]
    public async Task Pergunta_com_opcoes_vai_no_historico_de_um_segmento_novo()
    {
        var team = await TeamAsync();
        _model.Call("ask_choice", new { question = "Qual remédio?", options = new[] { "Losartana", "AAS" } });
        var asked = await ReadAsync(await SendAsync(team.Owner, team.PatientId, "Dei o remédio"));
        _clock.Now = _clock.Now.AddHours(1);
        await SignInAsync(team.Owner, _accounts.Single(account => account.Client == team.Owner).Email);

        await ReadAsync(await AnswerChoiceAsync(team.Owner, team.PatientId, "AAS", Id(asked)));

        var history = Text(_model.Requests[^1]["messages"]![0]!["content"]![0]!, "text");
        Assert.Contains("Qual remédio?", history);
        Assert.Contains("""["Losartana","AAS"]""", history);
    }

    [Fact]
    public async Task Plano_sai_com_as_datas_no_fuso_do_paciente_e_sem_ruido()
    {
        var team = await TeamAsync();
        var item = await AddItemAsync(team.Owner, team.PatientId, "medications", NewMedication());
        await ReadAsync(await PutItemAsync(
            team.Owner, team.PatientId, "medications", item, NewMedication(strength: "100 mg"),
            _clock.Now.AddDays(1)));

        var run = await RunToolAsync(team.Owner, team.PatientId, "get_plan", "{}");

        var medication = Assert.Single(run.Json["medications"]!.AsArray())!;
        Assert.Equal("2030-01-01 23:00", Text(medication, "effectiveFrom"));
        Assert.Equal("2030-01-02 23:00", Text(medication["upcoming"]!, "effectiveFrom"));
        Assert.Null(medication["createdAt"]);
        Assert.Null(medication["version"]);
    }

    [Fact]
    public async Task Tetos_guardam_os_mais_recentes_e_contam_o_que_ficou_de_fora()
    {
        var team = await TeamAsync();
        await UsingDatabaseAsync(async database =>
        {
            database.AddRange(Enumerable.Range(0, 151).Select(number => MoodRecord(team, number)));
            database.AddRange(Enumerable.Range(0, 31).Select(number => PendingNotice(team, number)));
            await database.SaveChangesAsync(Cancellation);
        });

        var records = await RunToolAsync(team.Owner, team.PatientId, "get_records", AllRecords);
        var day = await RunToolAsync(team.Owner, team.PatientId, "get_day_tasks", Today);
        var pending = await RunToolAsync(team.Owner, team.PatientId, "get_pending_items", "{}");

        AssertCapped(records, "records", "note", kept: 150, omitted: 1, first: "1", last: "150");
        AssertCapped(day, "extraRecords", "note", kept: 50, omitted: 101, first: "101", last: "150");
        AssertCapped(pending, "items", "title", kept: 30, omitted: 1, first: "30", last: "1");
    }

    private static void AssertCapped(
        ToolRun run, string list, string field, int kept, int omitted, string first, string last)
    {
        var items = run.Json[list]!.AsArray();
        Assert.Equal((kept, omitted), (items.Count, run.Json["omitted"]!.GetValue<int>()));
        Assert.Equal((first, last), (Text(items[0]!, field), Text(items[^1]!, field)));
    }

    /// <summary>Um avulso por minuto, até a hora do relógio; a nota diz a ordem.</summary>
    private CareRecord MoodRecord(Team team, int number)
    {
        var at = _clock.Now.AddMinutes(number - 150);
        return new()
        {
            Id = Guid.CreateVersion7(),
            PatientId = team.PatientId,
            AuthorUserId = team.OwnerId,
            Type = RecordType.Mood,
            Title = "",
            Status = RecordStatus.Done,
            Note = $"{number}",
            Data = """{"type": "mood", "mood": "normal"}""",
            At = at,
            CreatedAt = at,
            ReceivedAt = at,
            UpdatedAt = at,
            Via = AuditVia.Form,
        };
    }

    /// <summary>Um item que não se agrupa; o título diz a ordem, e o maior é o mais novo.</summary>
    private InboxItem PendingNotice(Team team, int number) => new()
    {
        RecipientUserId = team.OwnerId,
        PatientId = team.PatientId,
        Kind = InboxKind.DailySummary,
        SubjectType = SubjectTypes.DailySummary,
        SubjectId = $"{number}",
        Title = $"{number}",
        Detail = "",
        Link = "/tarefas",
        HappenedAt = _clock.Now.AddMinutes(number - 30),
        CreatedAt = _clock.Now,
        Pending = true,
        Alert = false,
        DedupKey = $"teste:{number}",
    };

    [Fact]
    public async Task C8_14_Leitura_da_ficha_pela_ferramenta_fica_na_auditoria()
    {
        var team = await TeamAsync();

        await RunToolAsync(team.Caregiver, team.PatientId, "get_patient_summary", "{}");

        await UsingDatabaseAsync(async database =>
        {
            var entry = await database.AuditEntries.SingleAsync(
                entry => entry.Via == AuditVia.Assistant, Cancellation);
            Assert.Equal(
                ("view", nameof(Patient), (Guid?)team.CaregiverId),
                (entry.Action, entry.EntityType, entry.ActorUserId));
        });
    }

    [Fact]
    public async Task Pergunta_com_opcoes_fica_marcada_com_a_primeira_escolha()
    {
        var team = await TeamAsync();
        _model.Call("ask_choice", new { question = "Qual remédio?", options = new[] { "Losartana", "AAS" } });
        var asked = await ReadAsync(await SendAsync(team.Owner, team.PatientId, "Dei o remédio"));

        await ReadAsync(await AnswerChoiceAsync(team.Owner, team.PatientId, "AAS", Id(asked)));
        await ReadAsync(await AnswerChoiceAsync(team.Owner, team.PatientId, "Losartana", Id(asked)));

        Assert.Equal(("choice", "Qual remédio?"), (Text(asked, "kind"), Text(asked, "question")));
        Assert.Equal("""["Losartana","AAS"]""", asked["options"]!.ToJsonString());
        Assert.Null(asked["resolved"]);
        var page = await ConversationAsync(team.Owner, team.PatientId);
        Assert.Equal("AAS", Text(page["messages"]![1]!, "resolved"));
    }

    [Fact]
    public async Task Escolha_de_pergunta_alheia_ou_de_resposta_comum_e_recusada()
    {
        var team = await TeamAsync();
        _model.Call("ask_choice", new { question = "Qual?", options = new[] { "um", "dois" } });
        var asked = await ReadAsync(await SendAsync(team.Owner, team.PatientId, "Dei"));
        var plain = await ReadAsync(await SendAsync(team.Owner, team.PatientId, "Oi"));

        await AssertErrorAsync(
            await AnswerChoiceAsync(team.Family, team.PatientId, "um", Id(asked)),
            HttpStatusCode.BadRequest, "validation");
        await AssertErrorAsync(
            await AnswerChoiceAsync(team.Owner, team.PatientId, "um", Id(plain)),
            HttpStatusCode.BadRequest, "validation");
    }

    private async Task<ToolRun> RunToolAsync(HttpClient client, Guid patientId, string tool, string input)
    {
        _model.Call(tool, JsonNode.Parse(input)!);
        _model.Say("Pronto.");
        var reply = await ReadAsync(await SendAsync(client, patientId, "Como está?"));
        var result = _model.Requests[^1]["messages"]!.AsArray()
            .Last(message => Text(message!, "role") == "user")!["content"]![0]!;
        return new(reply, Text(result, "content"), result["is_error"]!.GetValue<bool>());
    }

    private static Task<HttpResponseMessage> AnswerChoiceAsync(
        HttpClient client, Guid patientId, string text, Guid choiceOf) =>
        client.PostAsJsonAsync(
            Messages(patientId), new { id = Guid.CreateVersion7(), text, choiceOf }, Cancellation);

    /// <summary>Um remédio, um registro, uma condição e um turno no dia 3, com os textos dados.</summary>
    private async Task FillAsync(
        HttpClient owner, Guid patientId, Guid caregiverId, string note, string medication, string condition)
    {
        await AddItemAsync(owner, patientId, "medications", NewMedication(medication));
        var record = NewRecord();
        record["note"] = note;
        await ReadAsync(await PostRecordAsync(owner, patientId, record));
        var profile = await GetAsync(owner, Route(patientId, "profile"));
        await ReadAsync(await PatchProfileAsync(
            owner, patientId, profile["version"]!, $$"""{"conditions": ["{{condition}}"]}"""));
        await ScheduleAsync(owner, patientId, NewShift(caregiverId, Local(3, 8), Local(3, 16)));
    }
}
