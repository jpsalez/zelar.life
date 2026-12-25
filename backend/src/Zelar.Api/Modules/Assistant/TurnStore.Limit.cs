using Microsoft.EntityFrameworkCore;
using Zelar.Api.Common;
using Zelar.Api.Modules.Patients;

namespace Zelar.Api.Modules.Assistant;

/// <summary>O limite diário de chamadas pagas por pessoa.</summary>
public partial class TurnStore
{
    /// <summary>
    /// A chamada paga fora da conversa (receita e relatório) conta no mesmo limite diário, como um turno já
    /// encerrado e sem mensagens.
    /// </summary>
    public async Task<Patient> CountPaidCallAsync(
        Guid patientId, Guid userId, Permission permission, CancellationToken cancellationToken)
    {
        await using var transaction = await database.Database.BeginTransactionAsync(cancellationToken);
        var patient = await PatientAccess.LockAsync(
            database, userId, patientId, permission, cancellationToken);
        await PatientAccess.RequireAiConsentAsync(database, patientId, cancellationToken);
        var now = clock.GetUtcNow();
        await RequireWithinDailyLimitAsync(userId, now, cancellationToken);
        var conversation = await ConversationAsync(patientId, userId, now, cancellationToken);
        database.Add(new AssistantTurn
        {
            MessageId = Guid.CreateVersion7(),
            ConversationId = conversation.Id,
            Status = TurnStatus.Done,
            StartedAt = now,
            Attempts = 1,
        });
        await database.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return patient;
    }

    private async Task RequireWithinDailyLimitAsync(
        Guid userId, DateTimeOffset now, CancellationToken cancellationToken)
    {
        // A trava do paciente não basta: o limite soma os pacientes. Vem sempre depois dela, nos dois chamadores.
        await database.Database.ExecuteSqlAsync(
            $"SELECT pg_advisory_xact_lock(hashtextextended({userId.ToString()}, 0))", cancellationToken);
        var used = await (
            from turn in database.AssistantTurns
            join owner in database.Conversations on turn.ConversationId equals owner.Id
            where owner.UserId == userId && turn.StartedAt > now.AddDays(-1)
            select turn.Attempts).SumAsync(cancellationToken);
        if (used >= options.Value.DailyLimit)
        {
            throw AssistantErrors.DailyLimit();
        }
    }
}
