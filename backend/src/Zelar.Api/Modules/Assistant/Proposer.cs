using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Zelar.Api.Common;
using Zelar.Api.Data;

namespace Zelar.Api.Modules.Assistant;

/// <summary>
/// Monta uma proposta sem gravar nada: ensaia a mudança pela regra do módulo dono, numa transação que nunca é
/// confirmada.
/// </summary>
public class Proposer(ZelarDbContext database, TimeProvider clock)
{
    public static readonly TimeSpan Lifetime = TimeSpan.FromHours(24);

    public async Task<ToolOutcome> ProposeAsync(
        ProposalTool tool, ToolCall call, CancellationToken cancellationToken)
    {
        try
        {
            return await RehearseAsync(tool, call, cancellationToken);
        }
        catch (ApiError error) when (error.Code == "forbidden")
        {
            return NoPermission(call.PersonText);
        }
        finally
        {
            // O ensaio foi desfeito no banco, não nos objetos.
            database.ChangeTracker.Clear();
        }
    }

    private async Task<ToolOutcome> RehearseAsync(
        ProposalTool tool, ToolCall call, CancellationToken cancellationToken)
    {
        // Sai sem commit: o banco fica como estava.
        await using var rehearsal = await database.BeginOrJoinAsync(cancellationToken);
        var patient = await PatientAccess.LockAsync(
            database, call.UserId, call.PatientId, tool.PermissionFor(call), cancellationToken);
        var context = new ProposalContext(call.UserId, patient, clock.GetUtcNow());
        var command = await tool.BuildAsync(call, context, cancellationToken);
        var card = await tool.PreviewAsync(command, context, cancellationToken);
        await tool.ApplyAsync(command, context, cancellationToken);
        var shown = new
        {
            proposta = call.MessageId,
            estado = "Proposta mostrada. Nada foi gravado: a pessoa precisa confirmar no cartão.",
            card.Change,
            card.Original,
            card.Rewritten,
        };
        return new(JsonSerializer.Serialize(shown, ModelRequest.Readable))
        {
            Closing = card with { Tool = tool.Name },
            Proposal = new()
            {
                PatientId = call.PatientId,
                UserId = call.UserId,
                MessageId = call.MessageId,
                Tool = tool.Name,
                Command = command,
                ExpiresAt = context.Now + Lifetime,
            },
        };
    }

    private static ToolOutcome NoPermission(string personText) =>
        new("Quem fala não tem permissão para isso. Nada foi proposto.")
        {
            Closing = new()
            {
                Text = "Você não pode fazer essa mudança, mas pode enviar uma sugestão a quem organiza o cuidado.",
                Kind = ReplyKind.NoPermission,
                Suggestion = personText,
            },
        };
}
