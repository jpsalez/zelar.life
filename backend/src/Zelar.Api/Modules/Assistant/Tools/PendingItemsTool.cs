using Microsoft.EntityFrameworkCore;
using Zelar.Api.Data;
using Zelar.Api.Modules.Inbox;

namespace Zelar.Api.Modules.Assistant.Tools;

public class PendingItemsTool(ZelarDbContext database, TimeProvider clock) : QueryTool(database, clock)
{
    private const int MaxItems = 30;

    public override string Name => "get_pending_items";

    public override string Description => "O que está esperando uma ação de quem fala, na tela Avisos.";

    protected override Source Source => new("Avisos", "/caixa-de-entrada");

    protected override async Task<object> QueryAsync(Query query, CancellationToken cancellationToken)
    {
        var items = await InboxQueries.ListAsync(
            Database, query.Call.UserId, "pending", query.Patient.Id, query.Now, cancellationToken);
        var shown = items.Take(MaxItems).ToList();
        // O aviso não repete a dúvida; quem a recebeu pode lê-la.
        var asked = shown.Where(item => item.Kind == InboxKind.Question).Select(item => item.SubjectId).ToList();
        var questions = await Database.Questions
            .Where(question => question.PatientId == query.Patient.Id && asked.Contains(question.Id.ToString()))
            .ToDictionaryAsync(question => question.Id.ToString(), question => question.Text, cancellationToken);
        return new
        {
            items = shown
                .Select(item => new
                {
                    item.Title,
                    item.Detail,
                    item.HappenedAt,
                    item.Count,
                    questionId = item.Kind == InboxKind.Question ? item.SubjectId : null,
                    question = questions.GetValueOrDefault(item.SubjectId),
                }),
            omitted = Math.Max(0, items.Length - MaxItems),
        };
    }
}
