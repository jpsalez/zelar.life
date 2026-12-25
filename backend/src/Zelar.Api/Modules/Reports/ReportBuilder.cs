namespace Zelar.Api.Modules.Reports;

/// <summary>As seções de cada tipo, na ordem da spec 07.</summary>
public static class ReportBuilder
{
    public static async Task<ReportBlock[]> BuildAsync(
        ReportType type, ReportData data, SourceBook book, CancellationToken cancellationToken) => type switch
        {
            ReportType.Doctor =>
            [
                MedicalSections.Medication(data, book),
                MedicalSections.Vitals(data, book),
                MedicalSections.Symptoms(data, book),
                // As perguntas são escritas por pessoas e ficam no relatório.
                new("questions", "Perguntas para o médico"),
            ],
            ReportType.Family =>
            [
                FamilySections.Mood(data, book),
                FamilySections.Behavior(data, book),
                FamilySections.Routine(data, book),
                FamilySections.Incidents(data, book),
                new(FamilySections.SensitiveKey, "Assuntos delicados"),
            ],
            ReportType.Care => await CareSections.AllAsync(data, book, cancellationToken),
            ReportType.Incidents =>
            [
                IncidentSections.Falls(data, book),
                await IncidentSections.EmergenciesAsync(data, book, cancellationToken),
                IncidentSections.Others(data, book),
            ],
            _ => throw new ArgumentOutOfRangeException(nameof(type)),
        };
}
