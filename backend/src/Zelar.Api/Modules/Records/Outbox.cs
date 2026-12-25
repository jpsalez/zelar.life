using System.Text.Json;
using Zelar.Api.Common;
using Zelar.Api.Data;
using Zelar.Api.Modules.Handoff;
using Zelar.Api.Modules.Plan;
using Zelar.Api.Modules.Shifts;
using Zelar.Api.Modules.Shopping;

namespace Zelar.Api.Modules.Records;

/// <summary>Aplica a fila do aparelho: na ordem recebida, uma transação por item (contrato 10).</summary>
public class Outbox(
    ZelarDbContext database, Guid userId, DateTimeOffset sentAt, DateTimeOffset now, JsonSerializerOptions json,
    ILogger logger)
{
    public async Task<OutboxResult[]> ApplyAsync(OutboxItem[] items, CancellationToken cancellationToken)
    {
        var results = new List<OutboxResult>();
        var rejected = new HashSet<Guid>();
        foreach (var item in items)
        {
            var result = item.DependsOn is { } dependency && rejected.Contains(dependency)
                ? Rejected(item, "dependency_rejected", "Depende de um envio que foi recusado.")
                : await ApplyItemAsync(item, cancellationToken);
            if (result.Outcome == OutboxOutcome.Rejected)
            {
                rejected.Add(item.Id);
            }

            results.Add(result);
        }

        return [.. results];
    }

    private async Task<OutboxResult> ApplyItemAsync(OutboxItem item, CancellationToken cancellationToken)
    {
        // O que um item recusado deixou pendente não pode ser gravado com o próximo.
        database.ChangeTracker.Clear();
        try
        {
            return item.Kind switch
            {
                "record" => await ApplyRecordAsync(item, cancellationToken),
                "shift" => await ApplyShiftAsync(item, cancellationToken),
                "handoff" => await ApplyHandoffAsync(item, cancellationToken),
                "supply" => await ApplySupplyAsync(item, cancellationToken),
                _ => Rejected(item, "unsupported_kind", "Este tipo de envio não é aceito."),
            };
        }
        catch (ApiError error)
        {
            return Rejected(item, error.Code, error.Message, error.Code == "conflict" ? error.Current : null);
        }
        // Um item com defeito não pode travar a fila. A exceção não vai para o log: pode trazer dado de saúde.
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            logger.LogError("Falha no item {ItemId} da fila", item.Id);
            return Rejected(item, "internal_error", "Algo deu errado. Tente de novo.");
        }
    }

    private async Task<OutboxResult> ApplyRecordAsync(OutboxItem item, CancellationToken cancellationToken)
    {
        switch (item.Operation)
        {
            case "create":
                var (created, isNew) = await RecordWriter.CreateAsync(
                    database, userId, item.PatientId, Read<RecordDraft>(item), new(sentAt, FromOutbox: true), now,
                    cancellationToken);
                return Applied(item, isNew, created.Flags);
            case "update":
                var (corrected, isCorrected) = await RecordWriter.CorrectAsync(
                    database, userId, item.PatientId, Read<OutboxTarget>(item).Id, Read<RecordChange>(item),
                    fromOutbox: true, now, cancellationToken);
                return Applied(item, isCorrected, corrected.Flags);
            case "delete":
                var isUndone = await RecordWriter.UndoAsync(
                    database, userId, item.PatientId, Read<OutboxTarget>(item).Id, Read<UndoRequest>(item).CreatedAt,
                    fromOutbox: true, now, cancellationToken);
                return Applied(item, isUndone, []);
            default:
                throw RecordRules.Invalid();
        }
    }

    private async Task<OutboxResult> ApplyShiftAsync(OutboxItem item, CancellationToken cancellationToken)
    {
        var origin = new RecordOrigin(sentAt, FromOutbox: true);
        var (shift, changed) = item.Operation switch
        {
            "create" => await ShiftWriter.StartAsync(
                database, userId, item.PatientId, Read<StartShiftRequest>(item), origin, now, cancellationToken),
            "update" => await ShiftWriter.EndAsync(
                database, userId, item.PatientId, Read<OutboxTarget>(item).Id, Read<EndShiftRequest>(item), origin,
                now, cancellationToken),
            _ => throw RecordRules.Invalid(),
        };
        return Applied(item, changed, shift.CheckTime ? [RecordFlag.CheckTime] : []);
    }

    /// <summary>"Li e assumo" é <c>update</c> da passagem; "Vi a mudança", <c>create</c>.</summary>
    private async Task<OutboxResult> ApplyHandoffAsync(OutboxItem item, CancellationToken cancellationToken)
    {
        switch (item.Operation)
        {
            case "update":
                var read = Read<QueuedHandoffRead>(item);
                var isRead = await HandoffReads.ConfirmAsync(
                    database, userId, item.PatientId, read.Id, read.ReadAt, fromOutbox: true, now, cancellationToken);
                return Applied(item, isRead, []);
            case "create":
                var seen = Read<QueuedPlanChangeSeen>(item);
                var isSeen = await PlanChanges.ConfirmAsync(
                    database, userId, item.PatientId, seen.VersionId, seen.SeenAt, fromOutbox: true,
                    cancellationToken);
                return Applied(item, isSeen, []);
            default:
                throw RecordRules.Invalid();
        }
    }

    /// <summary>Item novo é <c>create</c>; "Eu compro" e "Chegou", <c>update</c>.</summary>
    private async Task<OutboxResult> ApplySupplyAsync(OutboxItem item, CancellationToken cancellationToken)
    {
        switch (item.Operation)
        {
            case "create":
                var (_, action) = await ShoppingWriter.AddAsync(
                    database, userId, item.PatientId, Read<SupplyDraft>(item), fromOutbox: true, now,
                    cancellationToken);
                return Applied(item, action is not null, []);
            case "update":
                var (_, changed) = await ShoppingWriter.ActAsync(
                    database, userId, item.PatientId, Read<QueuedSupplyAction>(item), fromOutbox: true, now,
                    cancellationToken);
                return Applied(item, changed, []);
            default:
                throw RecordRules.Invalid();
        }
    }

    private T Read<T>(OutboxItem item)
    {
        try
        {
            return item.Payload.Deserialize<T>(json) ?? throw RecordRules.Invalid();
        }
        // A mensagem do erro pode trazer trechos do registro.
        catch (JsonException)
        {
            throw RecordRules.Invalid();
        }
    }

    private static OutboxResult Applied(OutboxItem item, bool changed, RecordFlag[] flags) =>
        !changed ? new(item.Id, OutboxOutcome.Duplicate)
        : flags.Length > 0 ? new(item.Id, OutboxOutcome.Flagged, flags)
        : new(item.Id, OutboxOutcome.Accepted);

    /// <param name="current">O que está gravado, quando o envio foi recusado por divergir dele.</param>
    private static OutboxResult Rejected(OutboxItem item, string code, string message, object? current = null) =>
        new(item.Id, OutboxOutcome.Rejected, Code: code, Message: message, Current: current);
}
