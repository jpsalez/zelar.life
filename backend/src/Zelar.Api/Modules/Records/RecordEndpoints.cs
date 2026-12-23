using System.Data;
using Microsoft.EntityFrameworkCore;
using Zelar.Api.Common;
using Zelar.Api.Data;
using Zelar.Api.Modules.Plan;

namespace Zelar.Api.Modules.Records;

public static class RecordEndpoints
{
    public static void MapRecords(this IEndpointRouteBuilder api)
    {
        var patient = api.MapGroup("/patients/{patientId:guid}").Requires(Permission.View);
        patient.MapGet("/tasks", GetTasksAsync);
        patient.MapGet("/vitals-ranges", GetVitalsRangesAsync);
    }

    private static async Task<CareTask[]> GetTasksAsync(
        Guid patientId, DateOnly date, ZelarDbContext database, TimeProvider clock,
        CancellationToken cancellationToken)
    {
        // Fora disso a conta de datas estoura.
        if (date.Year is < 2000 or > 2100)
        {
            throw new ApiError(400, "validation", "Confira a data.");
        }

        // O plano e os registros precisam ser do mesmo momento.
        await using var transaction = await database.Database.BeginTransactionAsync(
            IsolationLevel.RepeatableRead, cancellationToken);
        var patient = await database.Patients.SingleAsync(patient => patient.Id == patientId, cancellationToken);
        var now = clock.GetUtcNow();
        var items = await PlanQueries.ItemsAsync(database, patientId, cancellationToken);
        var since = DayTasks.AsNeededSince(items, now);
        var records = await database.CareRecords
            .AsNoTracking()
            .Where(record => record.PatientId == patientId && (record.ScheduledDate == date || record.At > since))
            .ToListAsync(cancellationToken);
        var names = await RecordQueries.UserNamesAsync(database, records, cancellationToken);
        return DayTasks.Generate(items, records, names, date, patient.TimeZone, now);
    }

    private static async Task<Dictionary<string, VitalsRange>> GetVitalsRangesAsync(
        Guid patientId, ZelarDbContext database, TimeProvider clock, CancellationToken cancellationToken) =>
        VitalsRules.Ranges(
            await PlanQueries.ItemsAsync(database, patientId, cancellationToken), clock.GetUtcNow());
}
