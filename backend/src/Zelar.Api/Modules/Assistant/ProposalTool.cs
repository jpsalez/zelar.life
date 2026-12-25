using System.ComponentModel.DataAnnotations;
using System.Text.Json;
using Zelar.Api.Common;
using Zelar.Api.Modules.Patients;
using Zelar.Api.Modules.Records;

namespace Zelar.Api.Modules.Assistant;

/// <summary>Sobre o que uma proposta é montada, ensaiada ou confirmada.</summary>
public record ProposalContext(Guid UserId, Patient Patient, DateTimeOffset Now);

/// <summary>O que a confirmação gravou.</summary>
/// <param name="InvitationCode">Só de um convite; não é guardado.</param>
/// <param name="Title">O do rastro, quando o do cartão tem um dado que não vai para ele.</param>
public record Applied(
    string EntityType, Guid EntityId, string? InvitationCode = null, string? Title = null, Guid? ReportId = null);

/// <summary>
/// Uma ferramenta de nível 3: monta o comando, mostra o que ele muda e, só na confirmação da pessoa, o grava pela
/// regra do módulo dono.
/// </summary>
public abstract class ProposalTool(Proposer proposer) : IAssistantTool
{
    public abstract string Name { get; }
    public abstract string Description { get; }
    public abstract IReadOnlyDictionary<string, JsonElement> Parameters { get; }

    /// <summary>Falso quando o antes e o depois são texto de conversa, que não vai à ação.</summary>
    public virtual bool KeepsText => true;

    public Task<ToolOutcome> ExecuteAsync(ToolCall call, CancellationToken cancellationToken) =>
        proposer.ProposeAsync(this, call, cancellationToken);

    /// <summary>Quem não tem esta permissão nem começa a proposta.</summary>
    public abstract Permission PermissionFor(ToolCall call);

    public abstract Task<string> BuildAsync(
        ToolCall call, ProposalContext context, CancellationToken cancellationToken);

    /// <summary>O cartão pelo estado atual.</summary>
    public abstract Task<ReplyBody> PreviewAsync(
        string command, ProposalContext context, CancellationToken cancellationToken);

    public abstract Task<Applied> ApplyAsync(
        string command, ProposalContext context, CancellationToken cancellationToken);
}

public abstract class ProposalTool<TCommand>(Proposer proposer) : ProposalTool(proposer)
{
    public sealed override async Task<string> BuildAsync(
        ToolCall call, ProposalContext context, CancellationToken cancellationToken) =>
        JsonSerializer.Serialize(await ReadAsync(call, context, cancellationToken), ApiJson.Options);

    public sealed override Task<ReplyBody> PreviewAsync(
        string command, ProposalContext context, CancellationToken cancellationToken) =>
        PreviewAsync(Parse(command), context, cancellationToken);

    public sealed override Task<Applied> ApplyAsync(
        string command, ProposalContext context, CancellationToken cancellationToken) =>
        ApplyAsync(Parse(command), context, cancellationToken);

    protected abstract Task<TCommand> ReadAsync(
        ToolCall call, ProposalContext context, CancellationToken cancellationToken);

    protected abstract Task<ReplyBody> PreviewAsync(
        TCommand command, ProposalContext context, CancellationToken cancellationToken);

    protected abstract Task<Applied> ApplyAsync(
        TCommand command, ProposalContext context, CancellationToken cancellationToken);

    protected static ReplyBody Confirmation(string title, string before, string after) => new()
    {
        Text = "Confira antes de confirmar.",
        Kind = ReplyKind.Confirm,
        Change = new(title, before, after),
    };

    /// <summary>As regras das telas que só a validação do pedido aplica.</summary>
    protected static void Validate(object request)
    {
        var errors = new List<ValidationResult>();
        if (!Validator.TryValidateObject(request, new(request), errors, validateAllProperties: true))
        {
            throw RecordRules.Invalid(string.Join(' ', errors.Select(error => error.ErrorMessage)));
        }
    }

    private static TCommand Parse(string command) =>
        JsonSerializer.Deserialize<TCommand>(command, ApiJson.Options)!;
}
