using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Zelar.Api.Common;
using Zelar.Api.Data;
using Zelar.Api.Modules.Patients;

namespace Zelar.Api.Modules.Assistant.Tools;

/// <param name="Now">A hora da consulta.</param>
public record Query(ToolCall Call, Patient Patient, DateTimeOffset Now);

/// <summary>
/// Uma consulta (nível 1): confere o vínculo de quem fala, responde em JSON com as horas no fuso do paciente e
/// aponta a tela de onde veio.
/// </summary>
public abstract class QueryTool(ZelarDbContext database, TimeProvider clock) : IAssistantTool
{
    public abstract string Name { get; }
    public abstract string Description { get; }

    public virtual IReadOnlyDictionary<string, JsonElement> Parameters { get; } =
        new Dictionary<string, JsonElement>();

    protected abstract Source Source { get; }
    protected ZelarDbContext Database => database;

    public async Task<ToolOutcome> ExecuteAsync(ToolCall call, CancellationToken cancellationToken)
    {
        await PatientAccess.RequireAsync(
            database, call.UserId, call.PatientId, Permission.View, cancellationToken);
        var patient = await database.Patients.AsNoTracking()
            .SingleAsync(entity => entity.Id == call.PatientId, cancellationToken);
        var result = await QueryAsync(new(call, patient, clock.GetUtcNow()), cancellationToken);
        return new(ToolResult.Write(result, patient.TimeZone)) { Source = Source };
    }

    protected abstract Task<object> QueryAsync(Query query, CancellationToken cancellationToken);
}
