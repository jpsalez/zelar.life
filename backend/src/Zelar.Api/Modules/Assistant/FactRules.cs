using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Zelar.Api.Common;
using Zelar.Api.Data;
using Zelar.Api.Modules.Patients;
using Zelar.Api.Modules.Plan;
using Zelar.Api.Modules.Records;
using Zelar.Api.Modules.Team;

namespace Zelar.Api.Modules.Assistant;

/// <summary>As regras dos fatos, das telas e do assistente. Chamadas com o paciente travado; quem chama grava.</summary>
public static partial class FactRules
{
    public const int MaxLength = 300;
    public const int MaxCurrent = 500;

    public static IQueryable<PatientFact> Current(ZelarDbContext database, Guid patientId) =>
        database.PatientFacts.Where(fact =>
            fact.PatientId == patientId && fact.DeletedAt == null && fact.ReplacedById == null);

    public static async Task<PatientFact> FindAsync(
        ZelarDbContext database, Guid patientId, Guid factId, CancellationToken cancellationToken) =>
        await Current(database, patientId).SingleOrDefaultAsync(fact => fact.Id == factId, cancellationToken)
        ?? throw ApiError.NotFound();

    /// <returns>O fato vigente que diz o mesmo, sem contar caixa, acento e pontuação.</returns>
    public static Task<PatientFact?> FindSameAsync(
        ZelarDbContext database, Guid patientId, string text, CancellationToken cancellationToken)
    {
        var words = TextWords.Of(text);
        return Current(database, patientId).FirstOrDefaultAsync(fact => fact.Words == words, cancellationToken);
    }

    public static async Task<PatientFact> AddAsync(
        ZelarDbContext database, Patient patient, Guid userId, Role[] roles, Guid id, string text, AuditVia via,
        Guid? replaces, DateTimeOffset now, CancellationToken cancellationToken)
    {
        text = await CheckAsync(database, patient, text, cancellationToken);
        if (await FindSameAsync(database, patient.Id, text, cancellationToken) is { } same)
        {
            throw RecordRules.Invalid($"Isso já está guardado (id {same.Id}: {same.Text}). Nada foi gravado.");
        }

        if (replaces is { } oldId)
        {
            var old = await FindAsync(database, patient.Id, oldId, cancellationToken);
            CheckCanChange(old, userId, roles);
            old.ReplacedById = id;
        }
        else if (await Current(database, patient.Id).CountAsync(cancellationToken) >= MaxCurrent)
        {
            throw new ApiError(409, "fact_limit", $"Já há {MaxCurrent} fatos guardados. Apague os que não valem.");
        }

        var fact = new PatientFact
        {
            Id = id,
            PatientId = patient.Id,
            Text = text,
            AuthorUserId = userId,
            Via = via,
            CreatedAt = now,
        };
        database.Add(fact);
        return fact;
    }

    /// <summary>O que vale para um texto novo ou corrigido.</summary>
    /// <returns>O texto aparado.</returns>
    public static async Task<string> CheckAsync(
        ZelarDbContext database, Patient patient, string text, CancellationToken cancellationToken)
    {
        await PatientAccess.RequireConsentAsync(database, patient.Id, cancellationToken);
        text = text.Trim();
        if (TextWords.Of(text).Length == 0)
        {
            throw RecordRules.Invalid("Escreva o que guardar.");
        }

        RecordRules.CheckLength(text, MaxLength);
        if (Dose().IsMatch(TextWords.Of(text)))
        {
            throw RecordRules.Invalid("Dose não é aprendizado: proponha a mudança no plano.");
        }

        var remedies = (await PlanQueries.ItemsAsync(database, patient.Id, cancellationToken))
            .Where(item => item.Kind == PlanItemKind.Medication && item.DeletedAt is null)
            .Select(item => PlanQueries.Read(item.Kind, PlanRules.Latest(item.Versions).Data).Name);
        if (PlanRules.FindAllergy(text, remedies) is { } remedy)
        {
            throw RecordRules.Invalid($"Remédio não é aprendizado ({remedy}): proponha a mudança no plano.");
        }

        return PlanRules.FindAllergy(text, patient.Allergies) is { } allergy
            ? throw RecordRules.Invalid($"Alergia não é aprendizado ({allergy}): ela fica na ficha.")
            : text;
    }

    public static bool CanChange(PatientFact fact, Guid userId, Role[] roles) =>
        fact.AuthorUserId == userId || roles.Contains(Role.Responsible);

    public static void CheckCanChange(PatientFact fact, Guid userId, Role[] roles)
    {
        if (!CanChange(fact, userId, roles))
        {
            throw new ApiError(403, "forbidden", "Só quem anotou ou o responsável pode mudar isso.");
        }
    }

    [GeneratedRegex(
        @"\b(\d+|um|uma|meio|meia|dois|duas|tres|quatro|cinco)\s*"
        + @"(mg|mcg|µg|g|ml|ui|gotas?|comprimidos?|capsulas?|unidades)\b")]
    private static partial Regex Dose();
}
