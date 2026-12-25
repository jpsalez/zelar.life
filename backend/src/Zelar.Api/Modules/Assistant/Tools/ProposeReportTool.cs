using System.Globalization;
using System.Text.Json;
using Zelar.Api.Common;
using Zelar.Api.Data;
using Zelar.Api.Modules.Reports;

namespace Zelar.Api.Modules.Assistant.Tools;

public class ProposeReportTool(ZelarDbContext database, Proposer proposer) : ProposalTool<ReportDraft>(proposer)
{
    public override string Name => "propose_report";

    public override string Description =>
        "Propõe gerar um relatório de até 90 dias: doctor (para o médico), family (para a família), care (do cuidado) "
        + "ou incidents (de ocorrências).";

    public override IReadOnlyDictionary<string, JsonElement> Parameters { get; } = new Dictionary<string, JsonElement>
    {
        ["type"] = ToolInput.Schema(ToolInput.OneOf<ReportType>()),
        ["from"] = ToolInput.Date,
        ["to"] = ToolInput.Date,
    };

    public override Permission PermissionFor(ToolCall call) => Permission.GenerateReport;

    protected override Task<ReportDraft> ReadAsync(
        ToolCall call, ProposalContext context, CancellationToken cancellationToken)
    {
        var type = RecordCareData.Choice<ReportType>(call.Text("type"));
        // Sem o texto por IA: a confirmação grava numa transação, e a chamada ao modelo não cabe nela.
        return Task.FromResult(new ReportDraft(type!.Value, call.Day("from"), call.Day("to"), WithoutAi: true));
    }

    // O período e a existência de registros são conferidos pelo ensaio da geração.
    protected override Task<ReplyBody> PreviewAsync(
        ReportDraft command, ProposalContext context, CancellationToken cancellationToken)
    {
        var type = command.Type switch
        {
            ReportType.Doctor => "para o médico",
            ReportType.Family => "para a família",
            ReportType.Care => "do cuidado",
            _ => "de ocorrências",
        };
        var period = string.Create(
            CultureInfo.InvariantCulture, $"De {command.From:dd/MM/yyyy} a {command.To:dd/MM/yyyy}, só com os dados");
        return Task.FromResult(Confirmation($"Gerar relatório {type}", "Ainda não gerado", period));
    }

    protected override async Task<Applied> ApplyAsync(
        ReportDraft command, ProposalContext context, CancellationToken cancellationToken)
    {
        var report = await ReportRules.CreateAsync(
            database, context.UserId, context.Patient.Id, command, context.Now, cancellationToken);
        return new(nameof(Report), report.Id, ReportId: report.Id);
    }
}
