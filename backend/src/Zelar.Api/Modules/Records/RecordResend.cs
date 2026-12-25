using System.Text.Json;
using System.Text.Json.Nodes;
using Zelar.Api.Common;

namespace Zelar.Api.Modules.Records;

/// <summary>O id de um registro que a pessoa já gravou, enviado de novo.</summary>
public static class RecordResend
{
    /// <summary>
    /// Só o mesmo conteúdo é reenvio: o que mudou no aparelho não pode passar por gravado. Vale o que o registro
    /// dizia ao nascer, porque a fila reenvia o lançamento junto com a correção e o desfazer que vieram depois dele.
    /// </summary>
    public static bool Matches(CareRecord existing, RecordDraft draft, bool fromOutbox)
    {
        if (existing.DeletedAt is not null && !fromOutbox)
        {
            return false;
        }

        (Guid?, DateOnly?, TimeOnly?) task =
            draft.TaskId is { } taskId ? RecordRules.ParseTaskId(taskId) : (null, null, null);
        var original = existing.Edits.MinBy(edit => edit.ReceivedAt) is { } first
            ? JsonNode.Parse(first.Before)!
            : RecordWriter.Snapshot(existing);
        var sent = new JsonObject
        {
            ["status"] = JsonSerializer.SerializeToNode(draft.Status, ApiJson.Options),
            ["reason"] = RecordRules.ReasonFor(draft.Status, draft.Reason),
            ["note"] = draft.Note,
            ["data"] = JsonNode.Parse(RecordData.Read(draft.Data).Json),
            // O banco guarda até o microssegundo.
            ["at"] = draft.At.ToUniversalTime().AddTicks(-(draft.At.Ticks % 10)),
        };
        return task == (existing.PlanItemId, existing.ScheduledDate, existing.ScheduledTime)
            && (existing.OverLimitReason is null || existing.OverLimitReason == draft.OverLimitReason)
            && JsonNode.DeepEquals(Reparsed(original), Reparsed(sent));
    }

    /// <summary>Instantes e números só se comparam depois de escritos do mesmo jeito.</summary>
    private static JsonNode Reparsed(JsonNode node) => JsonNode.Parse(node.ToJsonString(ApiJson.Options))!;
}
