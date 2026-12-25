namespace Zelar.Api.Modules.Patients;

public class Patient
{
    public Guid Id { get; init; } = Guid.CreateVersion7();
    public required string FullName { get; set; }
    public required string Nickname { get; set; }
    public required DateOnly BirthDate { get; set; }
    public required string Street { get; set; }
    public required string Complement { get; set; }
    public required string City { get; set; }
    public string? HealthPlanName { get; set; }
    public string? HealthPlanNumber { get; set; }
    public string[] Conditions { get; set; } = [];
    public string[] Allergies { get; set; } = [];
    public string Mobility { get; set; } = "";
    public string Personality { get; set; } = "";
    public TimeOnly? WakeUp { get; set; }
    public TimeOnly? Bedtime { get; set; }

    /// <summary>"Sem cuidador fixo": nenhuma cobertura é esperada, e a falta dela não vira horário vago.</summary>
    public bool NoCoverage { get; set; }
    public string TimeZone { get; init; } = "America/Sao_Paulo";
    public int PlanVersion { get; set; }
    public DateTimeOffset? DeleteAt { get; set; }
    public required DateTimeOffset CreatedAt { get; init; }
    public required Guid CreatedByUserId { get; init; }
    public uint Version { get; set; }
}

public class CoverageWindow
{
    public Guid Id { get; init; } = Guid.CreateVersion7();
    public required Guid PatientId { get; init; }
    public required int[] Days { get; init; }
    public required TimeOnly From { get; init; }
    public required TimeOnly To { get; init; }
}

public enum GivenAs
{
    Patient,
    Curator,
    Family,
}

public class Consent
{
    public Guid Id { get; init; } = Guid.CreateVersion7();
    public required Guid PatientId { get; init; }
    public required GivenAs GivenAs { get; init; }
    public required Guid GivenByUserId { get; init; }
    public required string GivenByName { get; init; }
    public required string OnBehalfOf { get; init; }
    public required DateTimeOffset GivenAt { get; init; }
    public string Version { get; init; } = "1.0";
    public bool HealthData { get; init; } = true;
    public required bool AiProcessing { get; init; }
    public required bool Photos { get; init; }
    public DateTimeOffset? RevokedAt { get; set; }
    public Guid? RevokedByUserId { get; set; }
    public DateTimeOffset? SupersededAt { get; set; }
}

public static class ConsentQueries
{
    public static IQueryable<Consent> Active(this IQueryable<Consent> consents) =>
        consents.Where(consent => consent.RevokedAt == null && consent.SupersededAt == null);
}
