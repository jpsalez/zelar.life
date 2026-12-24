using System.Text.Json.Nodes;
using Zelar.Api.Modules.Records;
using Zelar.Api.Modules.Shifts;

namespace Zelar.Api.Modules.Assistant.Tools;

/// <summary>Um registro sem as fotos e sem o que só a tela usa.</summary>
public record RecordFacts(
    Guid Id, string? Title, RecordStatus Status, DateTimeOffset At, string By, string? Reason, string? Note,
    string? OverLimitReason, bool OffShift, bool ByFamily, RecordFlag[] Flags, bool Corrected, JsonNode Data)
{
    public static RecordFacts From(CareRecordResponse record, string? title = null) => new(
        record.Id, string.IsNullOrEmpty(title) ? null : title, record.Status, record.At,
        ShiftCaregiver.FirstName(record.By.Name), record.Reason, record.Note, record.OverLimitReason,
        record.OffShift, record.ByFamily, record.Flags, record.Corrections.Length > 0, record.Data);
}
