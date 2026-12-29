namespace Zelar.Api.Modules.Records;

public static class RecordNames
{
    /// <summary>O nome do item do plano; no registro avulso, o do tipo.</summary>
    public static string Of(CareRecord record) => record.Title.Length > 0 ? record.Title : record.Type switch
    {
        RecordType.Medication => "Remédio",
        RecordType.Meal => "Refeição",
        RecordType.Bath => "Banho",
        RecordType.Vitals => "Sinais vitais",
        RecordType.Exercise => "Exercício",
        RecordType.Sleep => "Sono",
        RecordType.Incident => "Ocorrência",
        RecordType.Mood => "Humor",
        RecordType.Hygiene => "Higiene",
        RecordType.Hydration => "Água",
        RecordType.Repositioning => "Mudança de posição",
        RecordType.Diaper => "Troca de fralda",
        RecordType.Walk => "Caminhada",
        _ => "Cuidado",
    };
}
