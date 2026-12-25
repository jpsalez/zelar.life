using System.Net.Http.Json;
using System.Text.Json.Nodes;

namespace Zelar.Tests;

public sealed partial class PatientTests
{
    /// <summary>Terça, 8/1/2030, ao meio-dia em São Paulo: o período das sementes (2 a 7) já passou.</summary>
    private async Task AfterTheSeedWeekAsync(params HttpClient[] clients) =>
        await LaterAsync(Local(8, 12) - _clock.Now, clients);

    /// <summary>A hora local das sementes como o banco a guarda.</summary>
    private static DateTimeOffset Utc(int day, int hour) => Local(day, hour).ToUniversalTime();

    private async Task LaterAsync(TimeSpan time, HttpClient[] clients)
    {
        _clock.Now += time;
        foreach (var client in clients)
        {
            await SignInAsync(client, _accounts.Single(account => account.Client == client).Email);
        }
    }

    private async Task<JsonNode> SeedRecordAsync(
        HttpClient client, Guid patientId, DateTimeOffset at, string data, string status = "done",
        string? reason = null, string? taskId = null, string? note = null, bool confirmDuplicate = false)
    {
        var draft = NewRecord(status: status, at: at);
        draft["data"] = JsonNode.Parse(data);
        draft["reason"] = reason;
        draft["taskId"] = taskId;
        draft["note"] = note;
        draft["confirmDuplicate"] = confirmDuplicate;
        return await ReadAsync(await PostRecordAsync(client, patientId, draft));
    }

    private static object ReportRequest(
        string type, int fromDay = 2, int toDay = 7, bool withoutAi = true, bool allowIncomplete = false) => new
        {
            type,
            from = $"2030-01-{fromDay:00}",
            to = $"2030-01-{toDay:00}",
            withoutAi,
            allowIncomplete,
        };

    private static Task<HttpResponseMessage> PostReportAsync(HttpClient client, Guid patientId, object request) =>
        client.PostAsJsonAsync(Route(patientId, "reports"), request, Cancellation);

    private static async Task<JsonNode> GenerateAsync(
        HttpClient client, Guid patientId, string type, int fromDay = 2, int toDay = 7) =>
        await ReadAsync(await PostReportAsync(client, patientId, ReportRequest(type, fromDay, toDay)));

    private static string ReportRoute(JsonNode report, string resource = "") =>
        $"/api/v1/reports/{report["id"]}{resource}";

    private static JsonNode Block(JsonNode report, string key) =>
        report["blocks"]!.AsArray().Single(block => Text(block!, "key") == key)!;

    private static string[] BlockKeys(JsonNode report) =>
        [.. report["blocks"]!.AsArray().Select(block => Text(block!, "key"))];

    /// <summary>Os fatos de um bloco como "rótulo = valor".</summary>
    private static string[] Facts(JsonNode report, string key) =>
        [.. Block(report, key)["facts"]!.AsArray().Select(fact => $"{Text(fact!, "label")} = {Text(fact!, "value")}")];

    private static string[] ItemTexts(JsonNode report, string key) =>
        [.. Block(report, key)["items"]!.AsArray().Select(item => Text(item!, "text"))];

    private static Task<HttpResponseMessage> PostSourcesAsync(HttpClient client, JsonNode report, string[] ids) =>
        client.PostAsJsonAsync(ReportRoute(report, "/sources"), new { ids }, Cancellation);

    /// <summary>Todo número, item, ponto e citação tem fonte, e a rota das fontes a devolve.</summary>
    private static async Task<JsonArray> AssertSourcedAsync(HttpClient client, JsonNode report)
    {
        var cited = report["blocks"]!.AsArray()
            .SelectMany(block => new[] { "facts", "items", "quotes" }
                .SelectMany(list => block![list]!.AsArray())
                .Concat(block!["charts"]!.AsArray().SelectMany(chart => chart!["points"]!.AsArray())))
            .Select(element => element!["sources"]!.AsArray().Select(id => id!.GetValue<string>()).ToArray())
            .ToList();
        Assert.All(cited, Assert.NotEmpty);
        var ids = cited.SelectMany(sources => sources).Distinct().ToList();
        var response = await PostSourcesAsync(client, report, [.. ids, Guid.NewGuid().ToString()]);
        var sources = (await ReadAsync(response)).AsArray();
        Assert.Equal(ids.Order(), sources.Select(source => Text(source!, "id")).Order());
        return sources;
    }
}
