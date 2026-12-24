using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Zelar.Api.Common;
using Zelar.Api.Data;
using Zelar.Api.Modules.Records;
using Zelar.Api.Modules.Shifts;

namespace Zelar.Api.Modules.Assistant.Tools;

public enum ScheduleOperation
{
    Assign,
    Cancel,
    Volunteer,
    Confirm,
    Decline,
    Approve,
    Reject,
}

/// <param name="TargetId">O turno, o pedido ou o id do pedido novo.</param>
/// <param name="Input">Só em escalar e em "me prontifico".</param>
public record ScheduleCommand(ScheduleOperation Operation, Guid TargetId, Scope Scope, ShiftInput? Input);

public class ProposeScheduleChangeTool(ZelarDbContext database, Proposer proposer)
    : ProposalTool<ScheduleCommand>(proposer)
{
    public override string Name => "propose_schedule_change";

    public override string Description =>
        "Propõe mudar a escala: escalar (assign), tirar um turno (cancel), \"me prontifico\" (volunteer), "
        + "confirmar ou \"não posso\" (confirm, decline) e aprovar ou recusar um pedido (approve, reject).";

    public override IReadOnlyDictionary<string, JsonElement> Parameters { get; } = new Dictionary<string, JsonElement>
    {
        ["operation"] = ToolInput.Schema(ToolInput.OneOf<ScheduleOperation>()),
        ["shiftId"] = ToolInput.Described(
            "De get_schedule: o turno ou, em approve e reject, o pedido. Vazio em assign e volunteer."),
        ["memberId"] = ToolInput.Described("Só em assign: o id do cuidador, de get_schedule."),
        ["start"] = ToolInput.Described("Em assign e volunteer: AAAA-MM-DD HH:mm."),
        ["end"] = ToolInput.Described("Em assign e volunteer: AAAA-MM-DD HH:mm."),
        ["repeat"] = ToolInput.Described(
            "Só em assign: vazio (uma vez), daily, weekdays:1,3,5 (0 é domingo), every:N ou rotation:12x36."),
        ["until"] = ToolInput.Described("Último dia da repetição, AAAA-MM-DD; vazio para sem fim."),
        ["scope"] = ToolInput.Schema(new Dictionary<string, object>(ToolInput.OneOf<Scope>())
        {
            ["description"] = "Em cancel e decline de um turno que repete: só este ou este e os seguintes.",
        }),
    };

    public override Permission PermissionFor(ToolCall call) => Operation(call) switch
    {
        ScheduleOperation.Volunteer => Permission.VolunteerForShift,
        // Que o turno é de quem responde, a prévia e a regra conferem.
        ScheduleOperation.Confirm or ScheduleOperation.Decline => Permission.View,
        _ => Permission.Edit,
    };

    protected override Task<ScheduleCommand> ReadAsync(
        ToolCall call, ProposalContext context, CancellationToken cancellationToken)
    {
        var operation = Operation(call);
        var zone = context.Patient.TimeZone;
        var scope = RecordCareData.Choice<Scope>(call.Optional("scope")) ?? Scope.This;
        if (operation is not (ScheduleOperation.Assign or ScheduleOperation.Volunteer))
        {
            return Task.FromResult(new ScheduleCommand(operation, call.Id("shiftId"), scope, null));
        }

        var until = call.Optional("until") is { } day ? RecordRules.ParseDate(day) : (DateOnly?)null;
        var input = new ShiftInput(
            operation == ScheduleOperation.Assign ? call.Id("memberId") : context.UserId,
            Required(call.Moment("start", zone)), Required(call.Moment("end", zone)), Repeats(call), until);
        // A série pularia o primeiro dia, que é o que o cartão mostra.
        if (input.Repeat is WeekdaysRepeat { Days: var days }
            && !days.Contains((int)PatientTime.ToDate(input.Start, zone).DayOfWeek))
        {
            throw RecordRules.Invalid("O primeiro dia precisa ser um dos dias da repetição.");
        }

        return Task.FromResult(new ScheduleCommand(operation, Guid.CreateVersion7(), scope, input));
    }

    protected override Task<ReplyBody> PreviewAsync(
        ScheduleCommand command, ProposalContext context, CancellationToken cancellationToken) =>
        command.Operation switch
        {
            ScheduleOperation.Assign => PreviewAssignAsync(command.Input!, context, cancellationToken),
            ScheduleOperation.Volunteer => Task.FromResult(Confirmation(
                "Me prontificar", "Horário vago",
                $"{Label(new(command.Input!.Start, command.Input.End), context)}: "
                + "esperando o responsável aprovar")),
            ScheduleOperation.Approve or ScheduleOperation.Reject =>
                PreviewAnswerAsync(command, context, cancellationToken),
            _ => PreviewShiftAsync(command, context, cancellationToken),
        };

    protected override async Task<Applied> ApplyAsync(
        ScheduleCommand command, ProposalContext context, CancellationToken cancellationToken)
    {
        var (userId, patientId, now, id) = (context.UserId, context.Patient.Id, context.Now, command.TargetId);
        switch (command.Operation)
        {
            case ScheduleOperation.Assign:
                var shifts = await ScheduleWriter.CreateAsync(
                    database, userId, patientId, command.Input!, now, cancellationToken);
                // Uma série que só começa depois do horizonte ainda não tem turno.
                return new(nameof(Shift), shifts.FirstOrDefault()?.Id ?? Guid.Empty);
            case ScheduleOperation.Volunteer:
                var (request, _) = await ShiftRequestWriter.VolunteerAsync(
                    database, userId, patientId, new(id, command.Input!.Start, command.Input.End), now,
                    cancellationToken);
                return new(nameof(ShiftRequest), request.Id);
            case ScheduleOperation.Approve or ScheduleOperation.Reject:
                await ShiftRequestWriter.AnswerAsync(
                    database, userId, patientId, id, new(command.Operation == ScheduleOperation.Approve), now,
                    cancellationToken);
                return new(nameof(ShiftRequest), id);
            case ScheduleOperation.Cancel:
                await ScheduleWriter.DeleteAsync(
                    database, userId, patientId, id, command.Scope, now, cancellationToken);
                break;
            case ScheduleOperation.Confirm:
                await ShiftAnswers.ConfirmAsync(database, userId, patientId, id, now, cancellationToken);
                break;
            default:
                await ShiftAnswers.DeclineAsync(
                    database, userId, patientId, id, command.Scope, note: null, now, cancellationToken);
                break;
        }

        return new(nameof(Shift), id);
    }

    private async Task<ReplyBody> PreviewAssignAsync(
        ShiftInput input, ProposalContext context, CancellationToken cancellationToken)
    {
        var warnings = await ShiftCheck.WarningsAsync(
            database, context.UserId, context.Patient.Id, input, editedId: null, Scope.This, context.Now,
            cancellationToken);
        var name = await FirstNameAsync(context, input.CaregiverId, cancellationToken);
        string?[] parts =
        [
            Label(new(input.Start, input.End), context),
            ScheduleCardText.Of(input.Repeat, input.Until),
            input.CaregiverId == context.UserId ? "já confirmado" : "esperando confirmação",
            .. warnings.Select(ScheduleCardText.Of),
        ];
        return Confirmation(
            $"Escalar {name}", "Sem este turno", string.Join(" · ", parts.Where(part => part is not null)));
    }

    /// <summary>Tirar, confirmar ou "não posso" de um turno que ainda não começou.</summary>
    private async Task<ReplyBody> PreviewShiftAsync(
        ScheduleCommand command, ProposalContext context, CancellationToken cancellationToken)
    {
        var shift = await ScheduleWriter.FindAsync(
            database, context.Patient.Id, command.TargetId, cancellationToken);
        if (command.Operation != ScheduleOperation.Cancel && shift.UserId != context.UserId)
        {
            throw new ApiError(403, "forbidden", "Só quem foi escalado responde por este turno.");
        }

        if (shift.CanceledAt is not null || ScheduleRules.IsLocked(shift, context.Now))
        {
            throw ScheduleRules.Locked();
        }

        var period = Label(shift.PeriodAt(context.Now), context);
        var following = command.Scope == Scope.Following && shift.SeriesId is not null
            ? ", neste dia e nos seguintes"
            : "";
        return command.Operation switch
        {
            ScheduleOperation.Cancel => Confirmation(
                $"Tirar o turno de {await FirstNameAsync(context, shift.UserId, cancellationToken)}", period,
                $"Sem essa pessoa no horário{following}"),
            ScheduleOperation.Decline => Confirmation(
                "Avisar que não posso", period, $"O horário volta a ficar vago{following}"),
            _ => shift.ConfirmedAt is null
                ? Confirmation("Confirmar meu turno", $"{period}, esperando confirmação", $"{period}, confirmado")
                : throw RecordRules.Invalid("Este turno já está confirmado."),
        };
    }

    private async Task<ReplyBody> PreviewAnswerAsync(
        ScheduleCommand command, ProposalContext context, CancellationToken cancellationToken)
    {
        var request = await database.ShiftRequests.AsNoTracking().SingleOrDefaultAsync(
            entity => entity.Id == command.TargetId && entity.PatientId == context.Patient.Id, cancellationToken)
            ?? throw ApiError.NotFound();
        if (request.Status != ShiftRequestStatus.Pending || request.ExpiresAt <= context.Now)
        {
            throw RecordRules.Invalid("Este pedido já foi respondido, cancelado ou venceu.");
        }

        var name = await FirstNameAsync(context, request.UserId, cancellationToken);
        var before = $"{Label(new(request.Start, request.End), context)}: esperando resposta";
        return command.Operation == ScheduleOperation.Approve
            ? Confirmation(
                $"Aprovar o pedido de {name}", before,
                string.Join(" · ", await ApprovalAsync(request, name, context, cancellationToken)))
            : Confirmation($"Recusar o pedido de {name}", before, "Pedido recusado");
    }

    /// <summary>O turno criado, os avisos de jornada e os pedidos que a aprovação recusa junto.</summary>
    private async Task<string[]> ApprovalAsync(
        ShiftRequest request, string name, ProposalContext context, CancellationToken cancellationToken)
    {
        var input = new ShiftInput(request.UserId, request.Start, request.End, new NoRepeat());
        var warnings = await ShiftCheck.WarningsAsync(
            database, context.UserId, context.Patient.Id, input, editedId: null, Scope.This, context.Now,
            cancellationToken);
        var others = await database.ShiftRequests.AsNoTracking()
            .Where(other => other.PatientId == context.Patient.Id && other.Id != request.Id
                && other.Status == ShiftRequestStatus.Pending && other.Start < request.End
                && other.End > request.Start)
            .OrderBy(other => other.Start).ThenBy(other => other.Id)
            .ToListAsync(cancellationToken);
        List<string> parts =
        [
            $"{Label(new(request.Start, request.End), context)}: {name} escalado",
            .. warnings.Select(ScheduleCardText.Of),
        ];
        foreach (var other in others)
        {
            var asker = await FirstNameAsync(context, other.UserId, cancellationToken);
            parts.Add($"recusa o pedido de {asker} ({Label(new(other.Start, other.End), context)})");
        }

        return [.. parts];
    }

    /// <summary>Só de quem é ou foi da equipe deste paciente.</summary>
    private async Task<string> FirstNameAsync(
        ProposalContext context, Guid userId, CancellationToken cancellationToken)
    {
        var name = await (
            from user in database.Users
            where user.Id == userId && database.Memberships.Any(
                member => member.UserId == userId && member.PatientId == context.Patient.Id)
            select user.Name).SingleOrDefaultAsync(cancellationToken)
            ?? throw ApiError.NotFound();
        return ShiftCaregiver.FirstName(name);
    }

    private static string Label(TimeRange period, ProposalContext context) =>
        ShiftRules.Label(period, context.Patient.TimeZone);

    private static ScheduleOperation Operation(ToolCall call) =>
        RecordCareData.Choice<ScheduleOperation>(call.Optional("operation")) ?? throw RecordRules.Invalid();

    private static DateTimeOffset Required(DateTimeOffset? moment) =>
        moment ?? throw RecordRules.Invalid("Pergunte à pessoa o início e o fim.");

    private static Repeat Repeats(ToolCall call)
    {
        var parts = call.Text("repeat").Trim().Split(':', 2);
        var value = parts.Length > 1 ? parts[1] : "";
        int[] Numbers(char separator) => [.. value.Split(separator).Select(number =>
            int.TryParse(number, out var parsed) ? parsed : throw RecordRules.Invalid("Confira a repetição."))];
        return parts[0] switch
        {
            "" => new NoRepeat(),
            "daily" => new DailyRepeat(),
            "weekdays" => new WeekdaysRepeat(Numbers(',')),
            "every" => new EveryNDaysRepeat(Numbers(',')[0]),
            "rotation" when Numbers('x') is [var on, var off] => new RotationRepeat(on, off),
            _ => throw RecordRules.Invalid("Confira a repetição."),
        };
    }
}
