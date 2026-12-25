using System.Text.Json;
using Anthropic.Models.Beta.Messages;
using Microsoft.Extensions.Options;
using Zelar.Api.Common;
using Zelar.Api.Modules.Assistant;

namespace Zelar.Api.Modules.Reports;

/// <summary>O texto do agente, intocado, com o que foi descartado dele (spec 07, para auditoria).</summary>
/// <param name="Sent">O que cada id curto era.</param>
public record AiDraft(string Response, IReadOnlyDictionary<string, string> Sent, DiscardedSentence[] Discarded);

public record Narrative(IReadOnlyDictionary<string, ReportSentence[]> Sentences, AiDraft Draft, string Model);

/// <summary>A chamada das frases: uma só, sem ferramentas, sem transação aberta. Nada é gravado aqui.</summary>
public class ReportWriter(IAssistantModel model, IOptions<AiOptions> options, ILogger<ReportWriter> logger)
{
    private static readonly TimeSpan Deadline = TimeSpan.FromSeconds(90);

    private record DraftText(DraftSection[] Sections);

    public async Task<Narrative> WriteAsync(Report report, string timeZone, CancellationToken cancellationToken)
    {
        var prompt = ReportPrompt.Build(options.Value, report, timeZone);
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        deadline.CancelAfter(Deadline);
        var response = await AskAsync(report.PatientId, prompt, deadline.Token);
        // Uma resposta fora do formato pode vir certa na segunda vez.
        if (response.StopReason?.Raw() == "schema_enforcement_failed")
        {
            response = await AskAsync(report.PatientId, prompt, deadline.Token);
        }

        var stopReason = response.StopReason?.Raw();
        var text = ModelRequest.TextOf(response);
        // Recusa e corte não são aproveitados.
        if (stopReason != "end_turn" || Read(text) is not { } sections)
        {
            logger.LogWarning(
                "Resposta do relatório sem aproveitamento no paciente {PatientId}: {StopReason}",
                report.PatientId, stopReason);
            throw AssistantErrors.Unavailable();
        }

        var filtered = SentenceFilter.Apply(sections, prompt);
        var sent = prompt.Sent.ToDictionary(
            entry => entry.Key,
            entry => entry.Key.StartsWith('r') ? $"{entry.Value.Sources[0]}" : entry.Value.Text);
        return new(filtered.Accepted, new(SentenceFilter.WithoutNull(text), sent, filtered.Discarded), response.Model.Raw());
    }

    private Task<BetaMessage> AskAsync(Guid patientId, ReportPrompt prompt, CancellationToken cancellationToken) =>
        model.AskAsync(prompt.Request, logger, "relatório", patientId, cancellationToken, Deadline);

    /// <returns>Nulo se a resposta não segue o esquema.</returns>
    private static DraftSection[]? Read(string text)
    {
        try
        {
            var draft = JsonSerializer.Deserialize<DraftText>(text, ApiJson.Options);
            return draft?.Sections is { } sections && sections.All(IsComplete) ? sections : null;
        }
        // O segundo é o de um substituto solto num texto.
        catch (Exception exception) when (exception is JsonException or InvalidOperationException)
        {
            return null;
        }
    }

    private static bool IsComplete(DraftSection? section) =>
        section is { Key: not null, Sentences: not null }
        && section.Sentences.All(sentence => sentence is { Text: not null, Sources: not null }
            && sentence.Sources.All(source => source is not null));
}
