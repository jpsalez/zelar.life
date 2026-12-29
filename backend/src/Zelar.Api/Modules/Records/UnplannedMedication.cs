using System.Text.Json;
using Zelar.Api.Common;
using Zelar.Api.Data;
using Zelar.Api.Modules.Inbox;
using Zelar.Api.Modules.Patients;
using Zelar.Api.Modules.Plan;

namespace Zelar.Api.Modules.Records;

/// <summary>O remédio dado sem estar no plano: um sintomático ou um que está começando.</summary>
public static class UnplannedMedication
{
    private const int MaxNameLength = 100;

    /// <summary>O nome, que vira o título do registro; vazio nos lançados antes de haver nome.</summary>
    public static string NameIn(string data) =>
        (JsonSerializer.Deserialize<RecordData>(data, ApiJson.Options) as MedicationRecordData)?.Name?.Trim() ?? "";

    public static bool IsGiven(CareRecord record) =>
        record is { Type: RecordType.Medication, PlanItemId: null } && RecordMarks.IsTaken(record.Status);

    /// <summary>A alergia da ficha que o remédio dado contraria.</summary>
    public static string? AllergyOf(CareRecord record, Patient patient) =>
        IsGiven(record) ? PlanRules.FindAllergy(record.Title, patient.Allergies) : null;

    public static async Task<CareNotice> NoticeAsync(
        ZelarDbContext database, CareRecord record, Patient patient, CancellationToken cancellationToken) =>
        AllergyOf(record, patient) is not null ? CareNotice.AllergyMedication
        : await SimilarInPlanAsync(database, patient.Id, record.Title, record.At, cancellationToken) is not null
            ? CareNotice.SimilarToPlan
            : CareNotice.UnplannedMedication;

    public static void CheckName(string name)
    {
        if (name.Length == 0)
        {
            throw RecordRules.Invalid("Escreva o nome do remédio.");
        }

        RecordRules.CheckLength(name, MaxNameLength);
    }

    /// <summary>
    /// Registrado por fora, um remédio do plano deixaria a dose dele pendente, e alguém poderia dar de novo. O da
    /// ficha de alergias também pede confirmação.
    /// </summary>
    public static async Task RequireConfirmationAsync(
        ZelarDbContext database, Patient patient, string name, DateTimeOffset at, bool confirmAllergy,
        CancellationToken cancellationToken)
    {
        var planned = await SimilarInPlanAsync(database, patient.Id, name, at, cancellationToken);
        var allergy = confirmAllergy ? PlanRules.FindAllergy(name, patient.Allergies) : null;
        string?[] reasons =
        [
            allergy is null ? null
                : $"A ficha registra alergia a {allergy}. Se já foi dado, avise agora o responsável ou o médico.",
            planned is null ? null
                : $"O plano tem {PlanText.Title(planned)}. Se for o mesmo remédio, registre pela tarefa dele, "
                    + "para ninguém dar de novo.",
        ];
        var message = string.Join(' ', reasons.OfType<string>());
        if (message.Length > 0)
        {
            throw new ApiError(409, "medication_to_confirm", message);
        }
    }

    private static async Task<MedicationData?> SimilarInPlanAsync(
        ZelarDbContext database, Guid patientId, string name, DateTimeOffset at, CancellationToken cancellationToken)
    {
        var items = await PlanQueries.ItemsAsync(database, patientId, cancellationToken);
        return items.Where(item => DayTasks.IsActiveAt(item, at))
            .Select(item => PlanQueries.At(item, at))
            .OfType<MedicationData>()
            .FirstOrDefault(plan => IsSimilar(plan.Name, name));
    }

    /// <summary>
    /// "losartana 50mg" e "Losartana potássica": a primeira palavra de um aparece no outro. Sobra para mais, porque
    /// o engano só custa uma confirmação.
    /// </summary>
    private static bool IsSimilar(string planned, string said)
    {
        var (plannedWords, saidWords) = (Words(planned), Words(said));
        return plannedWords.Take(1).Any(saidWords.Contains) || saidWords.Take(1).Any(plannedWords.Contains);
    }

    private static string[] Words(string name) =>
        [.. TextWords.Of(name).Split(' ').Where(word => word.Length > 2 && word.All(char.IsLetter))];
}
