using System.Net.Http.Json;
using System.Text.Json.Nodes;
using Zelar.Api.Modules.Emergency;
using Zelar.Api.Modules.Handoff;
using Zelar.Api.Modules.Shifts;

namespace Zelar.Tests;

public sealed partial class PatientTests
{
    private const string Dose = """{"type": "medication", "dose": "50 mg"}""";

    [Fact]
    public async Task C9_1_Quatro_tipos_medico_com_adesao_apos_mudanca_de_plano_no_meio_do_periodo()
    {
        var team = await TeamAsync();
        var (owner, patientId) = (team.Owner, team.PatientId);
        var losartana = await AddItemAsync(owner, patientId, "medications", NewMedication());
        var asNeeded = NewMedication("Dipirona", "1 g");
        asNeeded["schedule"] = JsonNode.Parse(
            """{"kind": "as_needed", "reason": "Dor", "minIntervalHours": 6, "maxPerDay": 4}""");
        var dipirona = await AddItemAsync(owner, patientId, "medications", asNeeded);
        // De 2 a 4, 08:00 e 20:00; de 5 a 7, só 08:00.
        var morning = NewMedication();
        morning["schedule"] = JsonNode.Parse("""{"kind": "fixed", "times": ["08:00"]}""");
        await ReadAsync(await PutItemAsync(owner, patientId, "medications", losartana, morning, Local(5, 0)));
        await AfterTheSeedWeekAsync(owner);

        Task<JsonNode> DoseAsync(int day, int hour, string status = "done", string? reason = null) => SeedRecordAsync(
            owner, patientId, Local(day, hour), Dose, status, reason,
            $"{losartana["id"]}|2030-01-{day:00}|{hour:00}:00");
        await DoseAsync(2, 8);
        await DoseAsync(2, 20);
        await DoseAsync(3, 8);
        await DoseAsync(3, 20, "notDone", "Recusou");
        await DoseAsync(4, 8, "partial", "Cuspiu metade");
        var corrected = await DoseAsync(5, 8, "notDone", "Engano");
        var change = NewChange(corrected);
        (change["status"], change["reason"], change["correctionReason"]) = ("done", null, "Ela tomou");
        await ReadAsync(await PutRecordAsync(owner, patientId, corrected, change));
        await DoseAsync(6, 8, "notObserved", "Dormindo");
        var undone = await UndoRecordAsync(owner, patientId, await DoseAsync(7, 8), _clock.Now);
        Assert.True(undone.IsSuccessStatusCode);
        foreach (var day in new[] { 2, 4 })
        {
            await SeedRecordAsync(
                owner, patientId, Local(day, 10), """{"type": "medication", "dose": "1 g"}""",
                taskId: $"{dipirona["id"]}|2030-01-{day:00}");
        }

        foreach (var name in new[] { "Paracetamol", "paracetamol" })
        {
            await SeedRecordAsync(
                owner, patientId, Local(6, 11), $$"""{"type": "medication", "name": "{{name}}", "dose": "750 mg"}""");
        }

        foreach (var (day, systolic, diastolic) in new[] { (2, 130, 80), (4, 150, 90), (6, 120, 70) })
        {
            await SeedRecordAsync(
                owner, patientId, Local(day, 9),
                $$"""{"type": "vitals", "systolic": {{systolic}}, "diastolic": {{diastolic}}}""");
        }

        await SeedRecordAsync(
            owner, patientId, Local(3, 15),
            """{"type": "incident", "category": "unwell", "description": "Tontura", "severity": "moderate"}""");
        await SeedRecordAsync(
            owner, patientId, Local(6, 15),
            """{"type": "incident", "category": "fall", "description": "Escorregou", "severity": "mild"}""");

        var report = await GenerateAsync(owner, patientId, "doctor");

        Assert.Equal(["medication", "vitals", "symptoms", "questions"], BlockKeys(report));
        // Previstas 3 dias × 2 + 3 dias × 1 = 9. Feitas: 2/8h, 2/20h, 3/8h e a corrigida do dia 5 = 4.
        // Parcial 4/8h, não feita 3/20h, não observada 6/8h; sem registro 4/20h e a desfeita do dia 7. 4/9 = 44%.
        Assert.Equal(
            [
                "Losartana 50 mg: previstas = 9", "Losartana 50 mg: feitas = 4", "Losartana 50 mg: parciais = 1",
                "Losartana 50 mg: não feitas = 1", "Losartana 50 mg: não observadas = 1",
                "Losartana 50 mg: sem registro = 2", "Losartana 50 mg: adesão = 44% (4 de 9)",
                "Dipirona 1 g: usos se necessário = 2", "Mudanças no período = 1",
                "paracetamol: usos fora do plano = 2",
            ],
            Facts(report, "medication"));
        Assert.Equal(4, ItemTexts(report, "medication").Length);
        Assert.Contains("Losartana 50 mg: não feita. Motivo: Recusou", ItemTexts(report, "medication"));
        // Sistólica 130, 150, 120: média 133,33; só 150 passa de 139. Diastólica 80, 90, 70: só 90 passa de 89.
        Assert.Equal(
            [
                "Pressão sistólica: medidas = 3", "Pressão sistólica: mínimo = 120", "Pressão sistólica: máximo = 150",
                "Pressão sistólica: média = 133,3", "Pressão sistólica: fora da faixa = 1",
                "Pressão diastólica: medidas = 3", "Pressão diastólica: mínimo = 70",
                "Pressão diastólica: máximo = 90", "Pressão diastólica: média = 80",
                "Pressão diastólica: fora da faixa = 1",
            ],
            Facts(report, "vitals"));
        var chart = Block(report, "vitals")["charts"]![0]!;
        Assert.Equal("[90,139]", chart["normal"]!.ToJsonString());
        Assert.Equal(
            [false, true, false],
            chart["points"]!.AsArray().Select(point => point!["outOfRange"]!.GetValue<bool>()));
        Assert.Equal(["Episódios de mal-estar = 1"], Facts(report, "symptoms"));
        Assert.Equal(["Mal-estar (moderada). Tontura"], ItemTexts(report, "symptoms"));
        Assert.Equal("Maria Aparecida da Silva", Text(report["header"]!, "name"));
        Assert.Equal(87, report["header"]!["age"]!.GetValue<int>());
        Assert.True(report["withoutAi"]!.GetValue<bool>());
        Assert.False(report["incomplete"]!.GetValue<bool>());
        await AssertSourcedAsync(owner, report);
    }

    [Fact]
    public async Task C9_1_Quatro_tipos_familia()
    {
        var team = await TeamAsync();
        var (owner, patientId) = (team.Owner, team.PatientId);
        await AfterTheSeedWeekAsync(owner);
        Task<JsonNode> AddAsync(int day, int hour, string data, string status = "done", string? note = null) =>
            SeedRecordAsync(
                owner, patientId, Local(day, hour), data, status, status == "done" ? null : "Recusou", note: note);
        string Meal(string accepted, int fluids) =>
            $$"""{"type": "meal", "food": "Sopa", "accepted": "{{accepted}}", "fluidsMl": {{fluids}}}""";

        await AddAsync(2, 9, """{"type": "mood", "mood": "normal"}""");
        await AddAsync(2, 18, """{"type": "mood", "mood": "normal"}""");
        await AddAsync(3, 9, """{"type": "mood", "mood": "confused"}""", note: "Perguntou pela mãe");
        await AddAsync(4, 9, """{"type": "mood", "mood": "normal"}""");
        await AddAsync(2, 12, Meal("all", 200));
        await AddAsync(3, 12, Meal("half", 100));
        await AddAsync(4, 12, Meal("all", 0));
        await AddAsync(5, 12, Meal("all", 0), "notDone");
        await AddAsync(3, 7, """{"type": "sleep", "hours": 6, "wakeUps": 2}""");
        await AddAsync(4, 7, """{"type": "sleep", "hours": 7.5, "wakeUps": 1}""");
        await AddAsync(2, 10, """{"type": "bath", "kind": "shower"}""");
        await AddAsync(3, 10, """{"type": "bath", "kind": "bed"}""");
        await AddAsync(4, 16, """{"type": "exercise", "minutes": 10}""");
        await AddAsync(4, 17, """{"type": "hydration"}""");
        await AddAsync(5, 15, """{"type": "incident", "category": "fall", "description": "Queda", "severity": "mild"}""");
        await AddAsync(
            6, 15, """{"type": "incident", "category": "unwell", "description": "Enjoo", "severity": "moderate"}""");

        var report = await GenerateAsync(owner, patientId, "family");

        Assert.Equal(["mood", "behavior", "routine", "incidents", "sensitive"], BlockKeys(report));
        // Habitual em 2 e 4 (duas vezes no dia 2 contam um dia); confusão no dia 3.
        Assert.Equal(["Humor habitual = 2 dias", "Confusão = 1 dia"], Facts(report, "mood"));
        Assert.Equal(["Confusão: Perguntou pela mãe"], ItemTexts(report, "behavior"));
        // Líquidos: 200 + 100 = 300 ml em 2 dias = 150. Sono: (6 + 7,5) / 2 = 6,75; despertares (2 + 1) / 2 = 1,5.
        Assert.Equal(
            [
                "Refeições em que comeu tudo = 2", "Refeições em que comeu metade = 1",
                "Líquidos nas refeições = 300 ml", "Líquidos por dia com registro = 150 ml",
                "Sono: média de horas = 6,8", "Sono: média de despertares = 1,5", "Registros de água = 1",
                "Banhos = 2", "Exercícios = 1",
            ],
            Facts(report, "routine"));
        Assert.Equal(["Refeição: não feita. Motivo: Recusou"], ItemTexts(report, "routine"));
        Assert.Equal(["Ocorrências leves = 1", "Ocorrências moderadas = 1"], Facts(report, "incidents"));
        Assert.Equal(2, ItemTexts(report, "incidents").Length);
        Assert.Empty(Block(report, "sensitive")["quotes"]!.AsArray());
        await AssertSourcedAsync(owner, report);
    }

    [Fact]
    public async Task C9_1_Quatro_tipos_cuidado_e_C5_4_o_noturno_conta_no_dia_do_inicio()
    {
        var team = await TeamAsync();
        var (owner, patientId) = (team.Owner, team.PatientId);
        var lunch = await AddMealAsync(team, "12:00");
        var version = (await GetAsync(owner, Route(patientId, "profile")))["version"]!;
        await ReadAsync(await PatchProfileAsync(
            owner, patientId, version,
            """{"coverage": [{"days": [0,1,2,3,4,5,6], "from": "08:00", "to": "18:00"}]}"""));
        await AfterTheSeedWeekAsync(owner);
        await UsingDatabaseAsync(async database =>
        {
            Shift Worked(int day, int hour, double hours)
            {
                var (start, end) = (Utc(day, hour), Utc(day, hour).AddHours(hours));
                var shift = new Shift
                {
                    Id = Guid.CreateVersion7(),
                    PatientId = patientId,
                    UserId = team.CaregiverId,
                    LocalDate = new(2030, 1, day),
                    PlannedStart = start,
                    PlannedEnd = end,
                    StartedAt = start,
                    EndedAt = end,
                    UpdatedAt = end,
                };
                database.Add(shift);
                return shift;
            }

            Worked(2, 22, 8);
            var whole = Worked(3, 8, 10);
            Worked(4, 8, 4);
            var night = Worked(4, 22, 8);
            foreach (var shift in new[] { whole, night })
            {
                database.Add(new Handoff
                {
                    Id = Guid.CreateVersion7(),
                    PatientId = patientId,
                    ShiftId = shift.Id,
                    FromUserId = team.CaregiverId,
                    ShiftStart = shift.StartedAt!.Value,
                    ShiftEnd = shift.EndedAt!.Value,
                    SentAt = shift.EndedAt.Value,
                    ReceivedAt = shift.EndedAt.Value,
                    Summary = "Dia calmo",
                    Note = "Comprar fralda",
                });
            }

            await database.SaveChangesAsync(Cancellation);
        });
        await SeedRecordAsync(
            owner, patientId, Local(3, 12), """{"type": "meal", "food": "Arroz", "accepted": "all", "fluidsMl": 0}""",
            taskId: $"{lunch}|2030-01-03|12:00");
        await SeedRecordAsync(
            owner, patientId, Local(4, 12), """{"type": "meal", "food": "", "accepted": "all", "fluidsMl": 0}""",
            "notDone", "Sem fome", $"{lunch}|2030-01-04|12:00");

        // Só há dois dias com registro: a passagem enviada no dia 5 é do turno do dia 4.
        var report = await ReadAsync(await PostReportAsync(
            owner, patientId, ReportRequest("care", 3, 4, allowIncomplete: true)));

        Assert.Equal(["shifts", "tasks", "handoffs"], BlockKeys(report));
        // Turnos do dia 3 (10 h), do dia 4 (4 h) e o noturno do dia 4 (8 h) = 22 h; o noturno do dia 2 fica fora.
        // Cobertura das 8 às 18: só falta o dia 4 das 12 às 18, 6 h.
        Assert.Equal(
            [
                "Turnos realizados = 3", "Horas de turno = 22 h 00", "Horários sem ninguém = 1",
                "Horas sem ninguém = 6 h 00",
            ],
            Facts(report, "shifts"));
        Assert.Contains("Sem ninguém de 04/01 às 12:00 até 04/01 às 18:00.", ItemTexts(report, "shifts"));
        Assert.Equal(
            [
                "Tarefas previstas = 2", "Tarefas feitas = 1", "Tarefas feitas em parte = 0",
                "Tarefas não feitas = 1", "Tarefas não observadas = 0", "Tarefas sem registro = 0",
            ],
            Facts(report, "tasks"));
        Assert.Equal(["Passagens = 2"], Facts(report, "handoffs"));
        Assert.Equal("Dia calmo\nRecado: Comprar fralda", ItemTexts(report, "handoffs")[0]);
        await AssertSourcedAsync(owner, report);
    }

    [Fact]
    public async Task C9_1_Quatro_tipos_ocorrencias()
    {
        var team = await TeamAsync();
        var (owner, patientId) = (team.Owner, team.PatientId);
        await AfterTheSeedWeekAsync(owner);
        foreach (var (day, hour, category) in new[] { (2, 9, "fall"), (4, 9, "unwell"), (7, 23, "other") })
        {
            await SeedRecordAsync(
                owner, patientId, Local(day, hour),
                $$"""{"type": "incident", "category": "{{category}}", "description": "D{{day}}", "severity": "mild"}""");
        }

        await UsingDatabaseAsync(async database =>
        {
            Emergency Closed(int day, EmergencyOutcome outcome, Guid? mergedInto = null) => new()
            {
                Id = Guid.CreateVersion7(),
                PatientId = patientId,
                TriggeredByUserId = team.CaregiverId,
                Reason = $"Caiu {day}",
                Source = EmergencySource.Button,
                StartedAt = Utc(day, 10),
                ReceivedAt = Utc(day, 10),
                CheckClock = false,
                RangAt = Utc(day, 10),
                ClosedAt = Utc(day, 11),
                ClosedByUserId = team.OwnerId,
                Outcome = outcome,
                MergedIntoId = mergedInto,
            };
            var first = Closed(3, EmergencyOutcome.Resolved);
            database.AddRange(first, Closed(5, EmergencyOutcome.Mistake));
            database.Add(Closed(3, EmergencyOutcome.Resolved, first.Id));
            await database.SaveChangesAsync(Cancellation);
        });

        var report = await GenerateAsync(owner, patientId, "incidents");

        Assert.Equal(["falls", "emergencies", "others"], BlockKeys(report));
        Assert.Equal(["Quedas = 1"], Facts(report, "falls"));
        // A juntada à do dia 3 não conta de novo.
        Assert.Equal(["Emergências = 2"], Facts(report, "emergencies"));
        Assert.StartsWith("Caiu 3. Resolvida, encerrada por ", ItemTexts(report, "emergencies")[0]);
        Assert.StartsWith("Caiu 5. Foi engano", ItemTexts(report, "emergencies")[1]);
        // O das 23h do dia 7 já é dia 8 em UTC, e entra pelo fuso do paciente.
        Assert.Equal(["Outros episódios = 2"], Facts(report, "others"));
        Assert.Equal(["Mal-estar (leve). D4", "Outra ocorrência (leve). D7"], ItemTexts(report, "others"));
        await AssertSourcedAsync(owner, report);
    }
}
