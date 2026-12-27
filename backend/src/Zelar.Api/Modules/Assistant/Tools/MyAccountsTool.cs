using System.Text.Json;
using Zelar.Api.Common;
using Zelar.Api.Data;
using Zelar.Api.Modules.Records;

namespace Zelar.Api.Modules.Assistant.Tools;

/// <summary>Só os relatos de quem fala, mesmo para o responsável.</summary>
public class MyAccountsTool(ZelarDbContext database, TimeProvider clock) : QueryTool(database, clock)
{
    public override string Name => "get_my_accounts";

    public override string Description => "Os relatos que a própria pessoa anotou, num período de até 31 dias.";

    public override IReadOnlyDictionary<string, JsonElement> Parameters { get; } =
        new Dictionary<string, JsonElement> { ["from"] = ToolInput.Date, ["to"] = ToolInput.Date };

    protected override Source Source => new("Seus relatos", "/assistente");

    protected override async Task<object> QueryAsync(Query query, CancellationToken cancellationToken)
    {
        var (from, end) = query.Call.Period();
        var zone = query.Patient.TimeZone;
        var accounts = await AccountRules.ListAsync(
            Database, query.Patient.Id, query.Call.UserId, PatientTime.ToInstant(from, TimeOnly.MinValue, zone),
            PatientTime.ToInstant(end, TimeOnly.MinValue, zone), cancellationToken);
        return new
        {
            accounts = accounts.Select(account => new { account.Id, account.Text, account.At, account.Involved }),
        };
    }
}
