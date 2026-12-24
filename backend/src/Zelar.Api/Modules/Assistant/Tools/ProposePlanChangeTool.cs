using System.Text.Json;
using Zelar.Api.Common;
using Zelar.Api.Data;
using Zelar.Api.Modules.Plan;
using Zelar.Api.Modules.Records;

namespace Zelar.Api.Modules.Assistant.Tools;

/// <param name="Data">O item inteiro como deve ficar; só em criar e mudar.</param>
/// <param name="EffectiveFrom">Nulo vale a partir da confirmação.</param>
public record PlanCommand(
    PlanOperation Operation, PlanItemKind Kind, Guid ItemId, uint Version, string? Data, string? Reason,
    DateTimeOffset? EffectiveFrom);

public enum PlanOperation
{
    Create,
    Update,
    Suspend,
    Reactivate,
}

public class ProposePlanChangeTool(ZelarDbContext database, Proposer proposer) : ProposalTool<PlanCommand>(proposer)
{
    private const int MaxReasonLength = 500;

    public override string Name => "propose_plan_change";

    public override string Description =>
        "Propõe criar, mudar, suspender ou reativar um remédio ou uma rotina do plano. Rotina de sinais vitais só "
        + "se cria na tela do Plano.";

    public override IReadOnlyDictionary<string, JsonElement> Parameters { get; } = new Dictionary<string, JsonElement>
    {
        ["operation"] = ToolInput.Schema(ToolInput.OneOf<PlanOperation>()),
        ["planItemId"] = ToolInput.Described("O id do item, de get_plan; vazio em create."),
        ["kind"] = ToolInput.Schema(ToolInput.OneOf<PlanItemKind>()),
        ["fields"] = PlanFields.Schema,
        ["reason"] = ToolInput.Described("Só em suspend: o motivo dito pela pessoa."),
        ["effectiveFrom"] = ToolInput.Described("Vale a partir de, AAAA-MM-DD HH:mm; vazio para já."),
    };

    public override Permission PermissionFor(ToolCall call) => Permission.Edit;

    protected override async Task<PlanCommand> ReadAsync(
        ToolCall call, ProposalContext context, CancellationToken cancellationToken)
    {
        var operation = RecordCareData.Choice<PlanOperation>(call.Optional("operation"))
            ?? throw RecordRules.Invalid();
        var kind = RecordCareData.Choice<PlanItemKind>(call.Optional("kind")) ?? throw RecordRules.Invalid();
        var item = operation == PlanOperation.Create
            ? null
            : await ItemAsync(context.Patient.Id, call.Id("planItemId"), kind, cancellationToken);
        // Sem data, mudar um item que ainda não começou não pode adiantar o início dele.
        var effectiveFrom = call.Moment("effectiveFrom", context.Patient.TimeZone)
            ?? (item is null ? null : FutureStart(item, context.Now));
        var reason = operation == PlanOperation.Suspend ? Reason(call) : null;
        var data = operation is PlanOperation.Create or PlanOperation.Update
            ? Data(call, context, kind, item is null ? null : Current(item, effectiveFrom ?? context.Now))
            : null;
        return new(operation, kind, item?.Id ?? Guid.Empty, item?.Version ?? 0, data, reason, effectiveFrom);
    }

    protected override async Task<ReplyBody> PreviewAsync(
        PlanCommand command, ProposalContext context, CancellationToken cancellationToken)
    {
        var zone = context.Patient.TimeZone;
        var proposed = command.Data is null ? null : PlanQueries.Read(command.Kind, command.Data);
        if (command.Operation == PlanOperation.Create)
        {
            return Confirmation(
                $"Adicionar {PlanText.Title(proposed!)}", "Não está no plano",
                PlanCardText.Since(PlanCardText.Of(proposed!), command.EffectiveFrom, zone));
        }

        var item = await ItemAsync(context.Patient.Id, command.ItemId, command.Kind, cancellationToken);
        var at = command.EffectiveFrom ?? context.Now;
        var current = Current(item, at);
        var title = PlanText.Title(current);
        var before = PlanCardText.Of(current);
        var (verb, was, becomes) = command.Operation switch
        {
            PlanOperation.Suspend => ("Suspender", before, $"Suspenso. Motivo: {command.Reason}"),
            PlanOperation.Reactivate => ("Reativar", "Suspenso", before),
            _ => ("Mudar", before, PlanCardText.Of(proposed!)),
        };
        var cancels = Cancels(item, at, context);
        if (was == becomes && cancels is null)
        {
            throw RecordRules.Invalid("Nada muda neste item.");
        }

        var stays = command.Operation == PlanOperation.Update
            && PlanRules.InForceOrFirst(item.Versions, at).Status == PlanItemStatus.Suspended
                ? " · continua suspenso"
                : "";
        return Confirmation(
            $"{verb} {title}", was,
            PlanCardText.Since(becomes, command.EffectiveFrom, zone) + stays + cancels);
    }

    protected override async Task<Applied> ApplyAsync(
        PlanCommand command, ProposalContext context, CancellationToken cancellationToken)
    {
        var (userId, patientId, now) = (context.UserId, context.Patient.Id, context.Now);
        var data = command.Data is null ? null : PlanQueries.Read(command.Kind, command.Data);
        var item = command.Operation switch
        {
            PlanOperation.Create => await PlanWriter.CreateAsync(
                database, userId, patientId, command.Kind, data!, command.EffectiveFrom, confirmAllergy: false, now,
                cancellationToken),
            PlanOperation.Update => await PlanWriter.UpdateAsync(
                database, userId, patientId, command.Kind, command.ItemId, command.Version, data!,
                command.EffectiveFrom, confirmAllergy: false, now, cancellationToken),
            _ => await PlanWriter.ChangeStatusAsync(
                database, userId, patientId, command.Kind, command.ItemId, command.Version, command.EffectiveFrom,
                command.Reason, now, cancellationToken),
        };
        return new(nameof(PlanItem), item.Id);
    }

    private async Task<PlanItem> ItemAsync(
        Guid patientId, Guid itemId, PlanItemKind kind, CancellationToken cancellationToken)
    {
        var item = await PlanQueries.ItemAsync(database, patientId, itemId, cancellationToken);
        return item.Kind == kind && item.DeletedAt is null ? item : throw ApiError.NotFound();
    }

    /// <returns>Nulo se o item já começou.</returns>
    private static DateTimeOffset? FutureStart(PlanItem item, DateTimeOffset now)
    {
        var start = item.Versions.Where(version => version.SupersededAt is null).Min(version => version.EffectiveFrom);
        return start > now ? start : null;
    }

    /// <summary>As mudanças agendadas que esta derruba. Trocar o próprio início não é cancelar uma.</summary>
    private static string? Cancels(PlanItem item, DateTimeOffset effectiveFrom, ProposalContext context)
    {
        var start = FutureStart(item, context.Now);
        var scheduled = PlanWriter.Superseded(item, effectiveFrom, context.Now)
            .Select(version => version.EffectiveFrom)
            .Where(from => from != start)
            .Order()
            .Select(from => PatientTime.DayAndTime(from, context.Patient.TimeZone))
            .ToList();
        return scheduled.Count == 0
            ? null
            : $" · cancela a mudança agendada para {PlanText.JoinList(scheduled)}";
    }

    private static PlanData Current(PlanItem item, DateTimeOffset at) =>
        PlanQueries.Read(item.Kind, PlanRules.InForceOrFirst(item.Versions, at).Data);

    private static string Reason(ToolCall call)
    {
        var reason = call.Optional("reason") ?? throw RecordRules.Invalid("Pergunte à pessoa o motivo.");
        RecordRules.CheckLength(reason, MaxReasonLength);
        return reason;
    }

    private static string Data(
        ToolCall call, ProposalContext context, PlanItemKind kind, PlanData? current)
    {
        var today = PatientTime.ToDate(context.Now, context.Patient.TimeZone);
        var data = PlanRules.Normalize(PlanFields.Read(call, kind, current, today));
        return PlanRules.Validate(data) is { Count: > 0 } errors
            ? throw RecordRules.Invalid(string.Join(' ', errors.Values.SelectMany(messages => messages)))
            : JsonSerializer.Serialize<object>(data, ApiJson.Options);
    }
}
