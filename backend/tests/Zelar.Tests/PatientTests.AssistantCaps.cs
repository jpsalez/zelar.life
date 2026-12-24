using Zelar.Api.Common;
using Zelar.Api.Modules.Inbox;
using Zelar.Api.Modules.Records;

namespace Zelar.Tests;

/// <summary>Os tetos das consultas do assistente.</summary>
public sealed partial class PatientTests
{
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
}
