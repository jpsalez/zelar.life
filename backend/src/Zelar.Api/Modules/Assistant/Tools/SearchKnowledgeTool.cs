using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Zelar.Api.Common;
using Zelar.Api.Data;
using Zelar.Api.Modules.Shifts;

namespace Zelar.Api.Modules.Assistant.Tools;

/// <summary>Procura na base de conhecimento o que quem fala pode ver.</summary>
public class SearchKnowledgeTool(ZelarDbContext database, KnowledgeSearch search) : IAssistantTool
{
    private const int MaxResults = 10;

    public string Name => "search_knowledge";

    public string Description =>
        "Procura, pelo sentido e pelas palavras, no que se sabe sobre o paciente: fatos aprendidos, ocorrências, "
        + "observações e motivos de registros e recados de passagem. Não traz relatos nem conversas. Vem primeiro o "
        + "mais parecido, que pode não responder à pergunta: confira pelo texto.";

    public IReadOnlyDictionary<string, JsonElement> Parameters { get; } = new Dictionary<string, JsonElement>
    {
        ["query"] = ToolInput.Described("O que se procura, como pergunta curta: \"o que acalma ela?\"."),
    };

    public async Task<ToolOutcome> ExecuteAsync(ToolCall call, CancellationToken cancellationToken)
    {
        await PatientAccess.RequireAsync(
            database, call.UserId, call.PatientId, Permission.View, cancellationToken);
        var timeZone = await database.Patients.Where(patient => patient.Id == call.PatientId)
            .Select(patient => patient.TimeZone)
            .SingleAsync(cancellationToken);
        var found = await search.FindAsync(
            call.UserId, call.PatientId, call.Text("query"), MaxResults, cancellationToken);
        var authors = found.Select(text => text.AuthorId).Distinct().ToList();
        var names = await database.Users.Where(user => authors.Contains(user.Id))
            .ToDictionaryAsync(user => user.Id, user => ShiftCaregiver.FirstName(user.Name), cancellationToken);
        var result = new
        {
            trechos = found.Select(text => new
            {
                // Só o fato se substitui pelo id.
                id = text.Source == KnowledgeSource.Fact ? text.Id : (Guid?)null,
                texto = text.Text,
                data = text.At,
                origem = OriginOf(text.Source),
                quem = names[text.AuthorId],
            }),
        };
        return new(ToolResult.Write(result, timeZone)) { Source = SourceOf(found.FirstOrDefault()) };
    }

    private static string OriginOf(KnowledgeSource source) => source switch
    {
        KnowledgeSource.Fact => "aprendido",
        KnowledgeSource.Record => "registro",
        _ => "passagem",
    };

    private static Source SourceOf(KnowledgeText? first) => first?.Source switch
    {
        KnowledgeSource.Record => new("Tarefas", "/tarefas"),
        KnowledgeSource.Handoff or KnowledgeSource.HandoffNote => new("Passagem", "/passagem-de-turno"),
        _ => new("Ficha", "/ficha"),
    };
}
