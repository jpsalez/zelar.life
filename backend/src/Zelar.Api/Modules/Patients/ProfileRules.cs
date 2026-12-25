namespace Zelar.Api.Modules.Patients;

/// <summary>O que a ficha aceita e como uma edição a muda.</summary>
public static class ProfileRules
{
    public static List<CoverageWindow> ToWindows(Guid patientId, CoverageData[] coverage) =>
        [.. coverage
            .Select(window => new CoverageWindow
            {
                PatientId = patientId,
                Days = [.. window.Days.Distinct().Order()],
                From = TimeText.Parse(window.From)!.Value,
                To = TimeText.Parse(window.To)!.Value,
            })
            .OrderBy(window => window.From).ThenBy(window => window.To)];

    public static void Apply(ProfileChanges changes, Patient patient)
    {
        patient.FullName = changes.FullName?.Trim() ?? patient.FullName;
        patient.Nickname = changes.Nickname?.Trim() ?? patient.Nickname;
        patient.BirthDate = changes.BirthDate ?? patient.BirthDate;
        if (changes.Address is { } address)
        {
            patient.Street = address.Street.Trim();
            patient.Complement = address.Complement.Trim();
            patient.City = address.City.Trim();
        }

        if (changes.ChangesHealthPlan)
        {
            patient.HealthPlanName = changes.HealthPlan?.Name.Trim();
            patient.HealthPlanNumber = changes.HealthPlan?.Number.Trim();
        }

        patient.Conditions = changes.Conditions is null ? patient.Conditions : Clean(changes.Conditions);
        patient.Allergies = changes.Allergies is null ? patient.Allergies : Clean(changes.Allergies);
        patient.Mobility = changes.Mobility?.Trim() ?? patient.Mobility;
        patient.Personality = changes.Personality?.Trim() ?? patient.Personality;
        patient.NoCoverage = changes.NoCoverage ?? patient.NoCoverage;
        if (changes.Routine?.WakeUp is { } wakeUp)
        {
            patient.WakeUp = TimeText.Parse(wakeUp);
        }

        if (changes.Routine?.Bedtime is { } bedtime)
        {
            patient.Bedtime = TimeText.Parse(bedtime);
        }
    }

    private static string[] Clean(string[] items) =>
        [.. items.Where(item => !string.IsNullOrWhiteSpace(item)).Select(item => item.Trim())];

    public static Dictionary<string, string[]> Validate(
        Patient patient, IEnumerable<CoverageWindow> coverage, DateTimeOffset now)
    {
        var errors = new Dictionary<string, string[]>();
        if (patient.FullName.Length == 0)
        {
            errors["fullName"] = ["Escreva o nome."];
        }

        if (patient.Nickname.Length == 0)
        {
            errors["nickname"] = ["Escreva como a pessoa gosta de ser chamada."];
        }

        var zone = TimeZoneInfo.FindSystemTimeZoneById(patient.TimeZone);
        var today = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(now, zone).DateTime);
        if (patient.BirthDate == default || patient.BirthDate > today)
        {
            errors["birthDate"] = ["Informe a data de nascimento."];
        }

        if (patient.Street.Length == 0 || patient.City.Length == 0)
        {
            errors["address"] = ["O endereço é obrigatório: ele é informado ao 192 numa emergência."];
        }

        if (coverage.Any(window => window.Days.Length == 0 || window.Days.Any(day => day is < 0 or > 6)))
        {
            errors["coverage"] = ["Escolha os dias da semana."];
        }

        if (patient.NoCoverage && coverage.Any())
        {
            errors["noCoverage"] = ["Sem cuidador fixo não tem horários de cobertura: apague os horários."];
        }

        return errors;
    }
}
