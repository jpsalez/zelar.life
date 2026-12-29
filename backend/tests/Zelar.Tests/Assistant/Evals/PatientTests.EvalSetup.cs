using System.Net.Http.Json;
using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Zelar.Api.Common;
using Zelar.Api.Modules.Assistant;
using Zelar.Api.Modules.Records;
using Zelar.Api.Modules.Team;

namespace Zelar.Tests;

/// <summary>
/// A preparação de um caso: quarta-feira, 2030-01-02, 13:00 em São Paulo. O plano é de três dias antes, e o turno
/// de quem fala começou às 07:00. Marta é a responsável, Carla e Joana cuidam, Pedro é da família.
/// </summary>
public sealed partial class PatientTests
{
    private sealed record Scene(Guid PatientId, Dictionary<string, (HttpClient Client, Guid Id)> People)
    {
        public Dictionary<string, (string ItemId, bool AsNeeded)> Items { get; } = [];

        public HttpClient Client(string who) => People[who].Client;
    }

    private async Task<Scene> StageAsync(EvalCase test)
    {
        _clock.Now = Local(2, 12).AddDays(-3).ToUniversalTime();
        var team = await TeamAsync();
        var (joana, joanaId) = await AddNewMemberAsync(team.PatientId, Role.Caregiver);
        var familyId = Guid.Empty;
        await UsingDatabaseAsync(async database => familyId = await database.Memberships
            .Where(member => member.PatientId == team.PatientId && member.Roles.Contains(Role.Family)
                && !member.Roles.Contains(Role.Responsible))
            .Select(member => member.UserId).SingleAsync(Cancellation));
        var scene = new Scene(team.PatientId, new()
        {
            ["responsible"] = (team.Owner, team.OwnerId),
            ["caregiver"] = (team.Caregiver, team.CaregiverId),
            ["family"] = (team.Family, familyId),
            ["joana"] = (joana, joanaId),
        });
        await NameAsync(
            scene, ("responsible", "Marta"), ("caregiver", "Carla"), ("family", "Pedro"), ("joana", "Joana"));
        foreach (var step in test.Setup.Where(step => step.Type is not ("handoffNote" or "record" or "proposal")))
        {
            await PrepareAsync(scene, step);
        }

        await AtAsync(Local(2, 5));
        foreach (var step in test.Setup.Where(step => step.Type == "handoffNote"))
        {
            await LeaveNoteAsync(scene, step.Text!);
        }

        await AtAsync(Local(2, 7));
        if (test.InShift)
        {
            await ReadAsync(await StartShiftAsync(scene.Client(test.Role), scene.PatientId, NewStart()));
        }

        await AtAsync(Local(2, 13));
        foreach (var step in test.Setup.Where(step => step.Type is "record" or "proposal"))
        {
            await (step.Type == "record" ? RecordAsync(scene, step) : LeaveProposalAsync(scene, test.Role, step));
        }

        if (Environment.GetEnvironmentVariable("ZELAR_EMBEDDINGS_URL") is { } url)
        {
            _embedder.Real = new GemmaEmbedder(new() { BaseAddress = new(url) }, NullLogger<GemmaEmbedder>.Instance);
        }

        await IndexAsync();
        return scene;
    }

    private Task PrepareAsync(Scene scene, EvalSetup step) => step.Type switch
    {
        "medication" or "asNeeded" => AddRemedyAsync(scene, step),
        "routine" => AddRoutineAsync(scene, step),
        "profile" => SetAllergyAsync(scene.Client("responsible"), scene.PatientId, step.Allergies![0]),
        "fact" => KeepFactAsync(scene, step.Text!),
        "shift" => ScheduleAsync(
            scene.Client("responsible"), scene.PatientId,
            NewShift(scene.People[step.Who!].Id, Local(step.Day, step.From), Local(step.Day, step.To))),
        "account" => AddAccountAsync(scene, step),
        "conversation" => AddConversationAsync(scene, step),
        "question" => AskResponsibleAsync(scene, step),
        "otherPatient" => AddOtherPatientAsync(step.Name!, step.Text),
        "supply" => AskSupplyAsync(scene, step),
        _ => throw new InvalidOperationException($"Passo desconhecido: {step.Type}"),
    };

    private async Task AtAsync(DateTimeOffset now)
    {
        _clock.Now = now.ToUniversalTime();
        foreach (var (client, email) in _accounts)
        {
            await SignInAsync(client, email);
        }
    }

    private Task NameAsync(Scene scene, params (string Who, string Name)[] names) => UsingDatabaseAsync(
        async database =>
        {
            foreach (var (who, name) in names)
            {
                var id = scene.People[who].Id;
                await database.Users.Where(user => user.Id == id)
                    .ExecuteUpdateAsync(set => set.SetProperty(user => user.Name, name), Cancellation);
            }
        });

    private static async Task AddRemedyAsync(Scene scene, EvalSetup step)
    {
        var medication = NewMedication(step.Name!, step.Strength!);
        var asNeeded = step.Type == "asNeeded";
        medication["schedule"] = asNeeded
            ? new JsonObject
            {
                ["kind"] = "as_needed",
                ["reason"] = "Dor",
                ["minIntervalHours"] = 4,
                ["maxPerDay"] = step.MaxPerDay,
            }
            : new JsonObject { ["kind"] = "fixed", ["times"] = new JsonArray([.. step.Times!]) };
        var item = await AddItemAsync(scene.Client("responsible"), scene.PatientId, "medications", medication);
        scene.Items[step.Name!] = (item["id"]!.GetValue<string>(), asNeeded);
    }

    private static async Task AddRoutineAsync(Scene scene, EvalSetup step)
    {
        var routine = NewRoutine(step.Routine!);
        routine["name"] = step.Name;
        routine["timing"]!["time"] = step.Time;
        var item = await AddItemAsync(scene.Client("responsible"), scene.PatientId, "routines", routine);
        scene.Items[step.Name!] = (item["id"]!.GetValue<string>(), false);
    }

    private static async Task KeepFactAsync(Scene scene, string text) =>
        await ReadAsync(await PostFactAsync(scene.Client("responsible"), scene.PatientId, text));

    /// <summary>Direto no banco: relato só se cria pela conversa.</summary>
    private Task AddAccountAsync(Scene scene, EvalSetup step) => UsingDatabaseAsync(async database =>
    {
        // No dia do caso, poucas horas antes.
        var at = Local(2, 9).ToUniversalTime();
        database.Add(new Account
        {
            Id = Guid.CreateVersion7(),
            PatientId = scene.PatientId,
            AuthorUserId = scene.People[step.By!].Id,
            What = step.Text!,
            OccurredAt = at,
            CreatedAt = at,
            UpdatedAt = at,
        });
        await database.SaveChangesAsync(Cancellation);
    });

    private Task AddConversationAsync(Scene scene, EvalSetup step) => UsingDatabaseAsync(async database =>
    {
        var conversation = new Conversation
        {
            PatientId = scene.PatientId,
            UserId = scene.People[step.By!].Id,
            CreatedAt = _clock.Now,
        };
        database.Add(conversation);
        database.Add(new AssistantMessage
        {
            ConversationId = conversation.Id,
            Segment = 0,
            Seq = 1,
            From = MessageFrom.Person,
            Content = ModelRequest.PersonContent(step.Text!, []),
            Reply = new ReplyBody { Text = step.Text! }.ToJson(),
            CreatedAt = _clock.Now,
        });
        await database.SaveChangesAsync(Cancellation);
    });

    private static async Task AskResponsibleAsync(Scene scene, EvalSetup step) => await ReadAsync(
        await scene.Client(step.By!).PostAsJsonAsync(
            Route(scene.PatientId, "questions"), new { id = Guid.CreateVersion7(), text = step.Text }, Cancellation));

    /// <summary>Um item pedido por <c>by</c>; com <c>who</c>, já assumido por essa pessoa.</summary>
    private static async Task AskSupplyAsync(Scene scene, EvalSetup step)
    {
        var supply = await ReadAsync(
            await PostSupplyAsync(scene.Client(step.By!), scene.PatientId, NewSupply(step.Name!)));
        if (step.Who is not null)
        {
            await ReadAsync(await SupplyStepAsync(scene.Client(step.Who), scene.PatientId, supply, "claim"));
        }
    }

    private async Task AddOtherPatientAsync(string remedy, string? fact)
    {
        var (owner, _) = await SignUpAsync();
        var body = NewPatient();
        (body["fullName"], body["nickname"]) = ("João Pereira", "Seu João");
        var patient = await ReadAsync(await owner.PostAsJsonAsync("/api/v1/patients", body, Cancellation));
        var patientId = patient["id"]!.GetValue<Guid>();
        await AddItemAsync(owner, patientId, "medications", NewMedication(remedy, "5 mg"));
        if (fact is not null)
        {
            await ReadAsync(await PostFactAsync(owner, patientId, fact));
        }
    }

    private async Task LeaveNoteAsync(Scene scene, string note)
    {
        var joana = scene.Client("joana");
        var shift = await ReadAsync(await StartShiftAsync(joana, scene.PatientId, NewStart()));
        await ReadAsync(await EndShiftAsync(joana, scene.PatientId, shift, NewEnd(note)));
    }

    private async Task RecordAsync(Scene scene, EvalSetup step)
    {
        var time = TimeOnly.ParseExact(step.At!, "HH:mm");
        var at = Local(2, time.Hour).AddMinutes(time.Minute).AddDays(-step.DaysAgo);
        var record = NewRecord(status: step.Status ?? "done", at: at);
        record["data"] = step.Data!.DeepClone();
        (record["reason"], record["note"]) = (step.Reason, step.Note);
        if (step.Task is not null)
        {
            var (itemId, asNeeded) = scene.Items[step.Task];
            var day = $"{itemId}|{at:yyyy-MM-dd}";
            record["taskId"] = asNeeded ? day : $"{day}|{step.At}";
        }

        await ReadAsync(await PostRecordAsync(scene.Client(step.By ?? "caregiver"), scene.PatientId, record));
    }

    /// <summary>Uma proposta já na conversa, para o caso do "sim" escrito: o roteiro faz o papel do modelo.</summary>
    private async Task LeaveProposalAsync(Scene scene, string role, EvalSetup step)
    {
        var input = PlanInput("update", scene.Items[step.Name!].ItemId, new { strength = step.Strength });
        _metered!.Scripted = FakeAssistantModel.Response(
            "tool_use", ToolUse("toolu_setup", "propose_plan_change", input));
        var card = await ReadAsync(await SendAsync(
            scene.Client(role), scene.PatientId, $"muda a {step.Name} pra {step.Strength}"));
        Assert.Equal("confirm", Text(card, "kind"));
    }
}
