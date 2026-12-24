using Microsoft.EntityFrameworkCore;
using Zelar.Api.Common;
using Zelar.Api.Data;
using Zelar.Api.Modules.Patients;

namespace Zelar.Api.Modules.Assistant.Tools;

public class PatientSummaryTool(ZelarDbContext database, TimeProvider clock) : QueryTool(database, clock)
{
    public override string Name => "get_patient_summary";

    public override string Description =>
        "Ficha: condições, alergias, mobilidade e \"Jeito dela\" (como a pessoa é e gosta de ser tratada).";

    protected override Source Source => new("Ficha", "/ficha");

    protected override async Task<object> QueryAsync(Query query, CancellationToken cancellationToken)
    {
        var patient = query.Patient;
        var memory = await Database.PatientMemories.AsNoTracking()
            .SingleOrDefaultAsync(entity => entity.PatientId == patient.Id, cancellationToken);
        Database.AddAudit(
            patient.Id, query.Call.UserId, "view", nameof(Patient), patient.Id, query.Now,
            via: AuditVia.Assistant);
        await Database.SaveChangesAsync(cancellationToken);
        return new
        {
            patient.Conditions,
            patient.Allergies,
            patient.Mobility,
            patient.Personality,
            memory = memory?.Text,
        };
    }
}
