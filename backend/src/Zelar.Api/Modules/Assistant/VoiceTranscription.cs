using System.Text.RegularExpressions;
using Zelar.Api.Common;
using Zelar.Api.Data;
using Zelar.Api.Modules.Plan;

namespace Zelar.Api.Modules.Assistant;

public record Transcript(string Text);

/// <summary>
/// Voz para texto (5.7), no chat, que envia direto, e nos motivos, que a pessoa revisa. Nada é gravado. A duração
/// (até 2 min) fica com o aparelho e o fornecedor, porque ler a do contêiner exigiria biblioteca.
/// </summary>
public partial class VoiceTranscription(
    ITranscriber transcriber, ZelarDbContext database, TranscriptionLimiter limiter, TimeProvider clock,
    ILogger<VoiceTranscription> logger)
{
    private const int MaxSizeMegabytes = 10;
    private const int MaxAudioBytes = MaxSizeMegabytes * 1024 * 1024;
    // O corpo leva também os cabeçalhos do multipart.
    public const int MaxBodyBytes = MaxAudioBytes + 64 * 1024;
    private static readonly TimeSpan Deadline = TimeSpan.FromSeconds(60);

    public async Task<Transcript> TranscribeAsync(
        Guid patientId, Guid userId, IFormFileCollection files, int? seconds, CancellationToken cancellationToken)
    {
        if (files is not [{ Name: "audio", Length: > 0 } file])
        {
            throw Invalid("Envie um áudio.");
        }

        if (file.Length > MaxAudioBytes)
        {
            throw new ApiError(413, "payload_too_large", $"O áudio passa de {MaxSizeMegabytes} MB.");
        }

        await using var audio = file.OpenReadStream();
        var mimeType = await MimeTypeOfAsync(audio, cancellationToken);
        await PatientAccess.RequireAiConsentAsync(database, patientId, cancellationToken);
        limiter.Take(userId);
        var heard = await AskAsync(patientId, audio, mimeType, seconds, cancellationToken);
        var text = HeardMedications.Fix(heard, await MedicationNamesAsync(patientId, cancellationToken));
        return new(text[..Math.Min(text.Length, MessageDraft.MaxTextLength)]);
    }

    private async Task<IEnumerable<string>> MedicationNamesAsync(Guid patientId, CancellationToken cancellationToken) =>
        (await PlanQueries.ItemsAsync(database, patientId, cancellationToken))
            .Where(item => item.Kind == PlanItemKind.Medication && item.DeletedAt is null)
            .Select(item => PlanQueries.At(item, clock.GetUtcNow()).Name);

    private async Task<string> AskAsync(
        Guid patientId, Stream audio, string mimeType, int? seconds, CancellationToken cancellationToken)
    {
        using var deadline = new CancellationTokenSource(Deadline, clock);
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(deadline.Token, cancellationToken);
        try
        {
            var heard = await transcriber.TranscribeAsync(audio, mimeType, seconds, linked.Token)
                .WaitAsync(linked.Token);
            // O chat e os registros recusam o caractere nulo, e a pessoa não conseguiria enviar o que ditou.
            var text = heard.Replace("\0", "");
            if (!string.IsNullOrWhiteSpace(Labels().Replace(text, "")))
            {
                return Labels().Replace(text, label => IsInaudible(label.Value) ? label.Value : "").Trim();
            }

            logger.LogWarning("Transcrição vazia no paciente {PatientId}", patientId);
        }
        catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
        {
            // Só o tipo: a mensagem do fornecedor pode trazer o que foi dito.
            logger.LogWarning(
                "Falha na transcrição no paciente {PatientId}: {Exception}", patientId, exception.GetType().Name);
        }

        throw AssistantErrors.TranscriptionFailed();
    }

    private static async Task<string> MimeTypeOfAsync(Stream audio, CancellationToken cancellationToken)
    {
        var header = new byte[8];
        var read = await audio.ReadAtLeastAsync(header, header.Length, false, cancellationToken);
        audio.Position = 0;
        return AudioSignature.MimeTypeOf(header.AsSpan(0, read)) ?? throw Invalid(AudioSignature.UnknownMessage);
    }

    // No ruído sem fala, o transcritor descreve o que ouviu: "[Som de chuva]". Já "[inaudível]" fica: falta algo.
    private static bool IsInaudible(string label) => label.Contains("inaud", StringComparison.OrdinalIgnoreCase);

    [GeneratedRegex(@"\[[^\]]*\]")]
    private static partial Regex Labels();

    private static ApiError Invalid(string message) => new(400, "validation", message);
}
