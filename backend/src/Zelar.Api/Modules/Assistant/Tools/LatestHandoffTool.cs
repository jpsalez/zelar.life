using Zelar.Api.Data;
using Zelar.Api.Modules.Handoff;

namespace Zelar.Api.Modules.Assistant.Tools;

public class LatestHandoffTool(ZelarDbContext database, TimeProvider clock) : QueryTool(database, clock)
{
    public override string Name => "get_latest_handoff";

    public override string Description =>
        "A passagem de turno mais recente que quem fala pode ver: resumo, recado, pendências e próximos.";

    protected override Source Source => new("Passagem de turno", "/passagem-de-turno");

    protected override async Task<object> QueryAsync(Query query, CancellationToken cancellationToken)
    {
        // A primeira do histórico: as regras de quem vê são as do módulo de passagem.
        var page = await HandoffQueries.PageAsync(
            Database, query.Call.UserId, query.Patient.Id, cursor: null, query.Now, cancellationToken);
        return new
        {
            latest = page.Items.Take(1).Select(handoff => new
            {
                handoff.From,
                handoff.To,
                handoff.ShiftStart,
                handoff.ShiftEnd,
                handoff.Summary,
                handoff.Note,
                handoff.Pending,
                handoff.PlanChanges,
                handoff.Upcoming,
                handoff.ReadAt,
            }),
        };
    }
}
