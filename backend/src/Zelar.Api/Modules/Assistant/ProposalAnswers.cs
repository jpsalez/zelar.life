using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Zelar.Api.Common;
using Zelar.Api.Data;
using Zelar.Api.Modules.Team;

namespace Zelar.Api.Modules.Assistant;

/// <summary>"Confirmar" e "Cancelar" do cartão, só por quem recebeu a proposta. O modelo não chega aqui.</summary>
public class ProposalAnswers(
    ZelarDbContext database, IEnumerable<IAssistantTool> tools, InvitationEmail email, TimeProvider clock)
{
    private const string Confirmed = "confirmed";
    public const string Sent = "sent";
    private const string Cancelled = "cancelled";

    public async Task<Message> ConfirmAsync(
        Guid patientId, Guid userId, Guid messageId, CancellationToken cancellationToken)
    {
        await using var transaction = await database.BeginOrJoinAsync(cancellationToken);
        var patient = await PatientAccess.LockAsync(
            database, userId, patientId, Permission.UseAssistant, cancellationToken);
        var (reply, card) = await CardAsync(patientId, userId, messageId, cancellationToken);
        if (card.Resolved is Confirmed or Sent)
        {
            return Message.Of(reply);
        }

        if (card.Resolved is not null)
        {
            throw Conflict("Esta proposta foi cancelada.");
        }

        await PatientAccess.RequireAiConsentAsync(database, patientId, cancellationToken);
        var context = new ProposalContext(userId, patient, clock.GetUtcNow());
        var pending = await FindAsync(reply, userId, cancellationToken);
        if (pending is null || pending.ExpiresAt <= context.Now)
        {
            throw new ApiError(409, "action_expired", "Esta proposta venceu. Peça de novo.");
        }

        var applied = await ApplyAsync(pending, card, context, cancellationToken);
        database.Remove(pending);
        var resolved = card.Kind == ReplyKind.Rewrite ? Sent : Confirmed;
        reply.Reply = (card with { Resolved = resolved, ReportId = applied.ReportId }).ToJson();
        await database.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return Message.Of(reply) with
        {
            InvitationCode = applied.InvitationCode,
            InvitationEmailed = await email.SendAsync(applied.EntityId, applied.InvitationCode),
        };
    }

    public async Task<Message> CancelAsync(
        Guid patientId, Guid userId, Guid messageId, CancellationToken cancellationToken)
    {
        await using var transaction = await database.BeginOrJoinAsync(cancellationToken);
        await PatientAccess.LockAsync(database, userId, patientId, Permission.UseAssistant, cancellationToken);
        var (reply, card) = await CardAsync(patientId, userId, messageId, cancellationToken);
        if (card.Resolved == Cancelled)
        {
            return Message.Of(reply);
        }

        if (card.Resolved is not null)
        {
            throw Conflict("Esta proposta já foi confirmada.");
        }

        if (await FindAsync(reply, userId, cancellationToken) is { } pending)
        {
            database.Remove(pending);
        }

        reply.Reply = (card with { Resolved = Cancelled }).ToJson();
        await database.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return Message.Of(reply);
    }

    /// <summary>
    /// Grava o que o cartão mostrou. Se o estado mudou e o cartão sairia diferente, nada é gravado.
    /// </summary>
    private async Task<Applied> ApplyAsync(
        PendingAction pending, ReplyBody card, ProposalContext context, CancellationToken cancellationToken)
    {
        var tool = tools.OfType<ProposalTool>().Single(tool => tool.Name == pending.Tool);
        ReplyBody current;
        try
        {
            current = await tool.PreviewAsync(pending.Command, context, cancellationToken);
        }
        catch (ApiError error) when (error.Code != "forbidden")
        {
            throw Changed();
        }

        if (current.Change != card.Change)
        {
            throw Changed();
        }

        database.Via = AuditVia.Assistant;
        Applied applied;
        try
        {
            applied = await tool.ApplyAsync(pending.Command, context, cancellationToken);
        }
        catch (ApiError error) when (error.Status == 404)
        {
            throw Changed();
        }

        database.Add(new AgentAction
        {
            Id = pending.Id,
            PatientId = pending.PatientId,
            UserId = pending.UserId,
            MessageId = pending.MessageId,
            Tool = pending.Tool,
            Level = 3,
            EntityType = applied.EntityType,
            EntityId = applied.EntityId,
            Before = tool.KeepsText ? Json(card.Change?.Before) : null,
            After = tool.KeepsText ? Json($"{applied.Title ?? card.Change!.Title}: {card.Change!.After}") : null,
            CreatedAt = context.Now,
        });
        return applied;
    }

    private async Task<(AssistantMessage Reply, ReplyBody Card)> CardAsync(
        Guid patientId, Guid userId, Guid messageId, CancellationToken cancellationToken)
    {
        var reply = await AssistantQueries.ReplyAsync(database, patientId, userId, messageId, cancellationToken);
        var card = ReplyBody.Parse(reply.Reply!);
        return card.Kind is ReplyKind.Confirm or ReplyKind.Rewrite
            ? (reply, card)
            : throw Conflict("Não há o que confirmar nesta mensagem.");
    }

    private Task<PendingAction?> FindAsync(
        AssistantMessage reply, Guid userId, CancellationToken cancellationToken) =>
        database.PendingActions.SingleOrDefaultAsync(
            action => action.MessageId == reply.ReplyToId && action.UserId == userId, cancellationToken);

    private static string? Json(string? text) => text is null ? null : JsonSerializer.Serialize(text, ApiJson.Options);

    private static ApiError Conflict(string message) => new(409, "conflict", message);

    private static ApiError Changed() => Conflict("Isto mudou desde a proposta. Peça de novo.");
}
