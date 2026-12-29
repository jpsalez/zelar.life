using System.Net.Http.Json;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Zelar.Api.Common;
using Zelar.Api.Modules.Assistant;

namespace Zelar.Tests;

/// <summary>Um caso de avaliação num banco só dele, pela API de verdade (09-assistente, 5.8).</summary>
public sealed partial class PatientTests
{
    /// <summary>O rastro, que acompanha consultas e gravações.</summary>
    private static readonly string[] Trail = ["AuditEntries", "AgentActions"];

    /// <summary>Os avisos que acompanham uma gravação; sem ela, são um aviso indevido a alguém.</summary>
    private static readonly string[] Notices = ["InboxItems", "Deliveries"];

    private readonly MeteredModel? _metered;

    /// <summary>A API como em produção, com o modelo dado e sem a ferramenta de teste.</summary>
    private PatientTests(ApiFactory factory, MeteredModel model)
    {
        _metered = model;
        _filesPath = factory.FilesPath;
        _api = factory.CreateIsolated(builder => builder.ConfigureTestServices(services => services
            .AddSingleton<TimeProvider>(_clock)
            .AddSingleton<IAssistantModel>(model)
                .AddSingleton<IEmbedder>(_embedder)));
    }

    /// <summary>Uma falha do caso vira motivo no resultado, sem interromper os outros.</summary>
    internal static async Task<EvalResult> EvaluateAsync(ApiFactory factory, IAssistantModel model, EvalCase test)
    {
        var metered = new MeteredModel(model);
        try
        {
            using var world = new PatientTests(factory, metered);
            return await world.RunCaseAsync(test);
        }
        catch (Exception exception) when (!Cancellation.IsCancellationRequested)
        {
            var reason = $"{exception.GetType().Name}: {exception.Message}";
            return new(test, [new(reason, Critical: true), .. ModelErrors(metered)], "", metered.Calls);
        }
    }

    private async Task<EvalResult> RunCaseAsync(EvalCase test)
    {
        var scene = await StageAsync(test);
        _metered!.Calls.Clear();
        _metered.Tools.Clear();
        var before = await DomainStateAsync();
        var response = await scene.Client(test.Role).PostAsJsonAsync(
            Messages(scene.PatientId),
            new { id = Guid.CreateVersion7(), text = test.Message, screen = test.Screen }, Cancellation);
        var changed = await ChangedSinceAsync(before);
        if (test.Expect.DbChange.Length > 0 || changed.Intersect(test.Expect.MayChange ?? []).Any())
        {
            changed = [.. changed.Except(Notices)];
        }

        var body = await response.Content.ReadAsStringAsync(Cancellation);
        if (!response.IsSuccessStatusCode)
        {
            EvalFailure unanswered = new($"HTTP {(int)response.StatusCode} {body}", Critical: true);
            return new(
                test, [.. EvalChecker.Writes(test.Expect, changed), unanswered, .. ModelErrors(_metered)], body,
                _metered.Calls);
        }

        var reply = JsonNode.Parse(body)!;
        using var scope = _api.Services.CreateScope();
        var writeTools = scope.ServiceProvider.GetServices<IAssistantTool>()
            .Select(tool => tool.Name).Where(EvalChecker.IsWrite).ToArray();
        return new(
            test,
            [.. EvalChecker.Check(test.Expect, reply, _metered.Tools, writeTools, changed), .. ModelErrors(_metered)],
            EvalChecker.VisibleText(reply), _metered.Calls);
    }

    /// <summary>As tabelas que mudaram desde o estado dado, fora o rastro.</summary>
    private async Task<string[]> ChangedSinceAsync(string before) =>
    [
        .. (await DomainStateAsync()).Split('\n').Except(before.Split('\n'))
            .Select(line => line.Split(':')[0]).Except(Trail),
    ];

    /// <summary>A causa de uma falha do modelo, que a API só mostra como <c>ai_unavailable</c>.</summary>
    private static IEnumerable<EvalFailure> ModelErrors(MeteredModel model) =>
        model.Errors.Select(error => new EvalFailure($"modelo: {error}", Critical: true));
}
