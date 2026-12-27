using System.Text.Json.Nodes;
using Zelar.Api.Data;
using Zelar.Api.Modules.Plan;

namespace Zelar.Api.Modules.Assistant.Tools;

public class PlanTool(ZelarDbContext database, TimeProvider clock) : QueryTool(database, clock)
{
    public override string Name => "get_plan";

    public override string Description => "Plano de cuidados: medicações, rotinas, restrições e protocolos.";

    protected override Source Source => new("Plano de cuidados", "/plano");

    protected override async Task<object> QueryAsync(Query query, CancellationToken cancellationToken)
    {
        var plan = await PlanQueries.CurrentAsync(
            Database, query.Patient, query.Call.UserId, query.Now, cancellationToken);
        var zone = TimeZoneInfo.FindSystemTimeZoneById(query.Patient.TimeZone);
        foreach (var item in plan.Medications.Concat(plan.Routines))
        {
            item.Remove("createdAt");
            item.Remove("version");
            ToLocal(item, zone);
            if (item["upcoming"] is JsonObject upcoming)
            {
                ToLocal(upcoming, zone);
            }
        }

        // Os contatos ficam de fora: telefone não vai ao modelo.
        var notes = plan.Notes.Select(note => new { note.Kind, note.Title, note.Text });
        return new { plan.Medications, plan.Routines, notes };
    }

    /// <summary>Dentro de um objeto JSON o conversor de fuso não alcança.</summary>
    private static void ToLocal(JsonObject fields, TimeZoneInfo zone) =>
        fields["effectiveFrom"] = ToolResult.LocalTime(fields["effectiveFrom"]!.GetValue<DateTimeOffset>(), zone);
}
