using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Zelar.Api.Common;
using Zelar.Api.Data;
using Zelar.Api.Modules.Inbox;
using Zelar.Api.Modules.Records;

namespace Zelar.Api.Modules.Assistant.Tools;

/// <param name="Id">O da dúvida: nova ou a que se responde.</param>
public record MessageCommand(bool Answer, Guid Id, string Original, string Rewritten);

public enum MessageKind
{
    Question,
    Answer,
}

public class ProposeMessageTool(ZelarDbContext database, Proposer proposer) : ProposalTool<MessageCommand>(proposer)
{
    public override string Name => "propose_message";

    public override string Description =>
        "Propõe mandar uma dúvida ou sugestão ao responsável, ou a resposta do responsável a uma dúvida.";

    public override IReadOnlyDictionary<string, JsonElement> Parameters { get; } = new Dictionary<string, JsonElement>
    {
        ["kind"] = ToolInput.Schema(ToolInput.OneOf<MessageKind>()),
        ["questionId"] = ToolInput.Described("Só em answer: o questionId, de get_pending_items."),
        ["original"] = ToolInput.Described("O recado com as palavras da pessoa."),
        ["rewritten"] = ToolInput.Described("O texto a enviar; igual ao original se não precisar mudar."),
    };

    public override bool KeepsText => false;

    public override Permission PermissionFor(ToolCall call) =>
        IsAnswer(call) ? Permission.Edit : Permission.View;

    protected override Task<MessageCommand> ReadAsync(
        ToolCall call, ProposalContext context, CancellationToken cancellationToken)
    {
        var answer = IsAnswer(call);
        var rewritten = call.Text("rewritten").Trim();
        return Task.FromResult(new MessageCommand(
            answer, answer ? call.Id("questionId") : Guid.CreateVersion7(),
            call.Optional("original") ?? rewritten, rewritten));
    }

    protected override async Task<ReplyBody> PreviewAsync(
        MessageCommand command, ProposalContext context, CancellationToken cancellationToken)
    {
        var question = command.Answer
            ? await UnansweredAsync(context.Patient.Id, command.Id, cancellationToken)
            : null;
        if (command.Original != command.Rewritten)
        {
            return new()
            {
                Text = "Confira o texto antes de enviar.",
                Kind = ReplyKind.Rewrite,
                Change = question is null ? null : new("Responder a dúvida", question.Text, command.Rewritten),
                Original = command.Original,
                Rewritten = command.Rewritten,
            };
        }

        return question is null
            ? Confirmation("Enviar a quem organiza o cuidado", "Ainda não enviado", command.Rewritten)
            : Confirmation("Responder a dúvida", question.Text, command.Rewritten);
    }

    protected override async Task<Applied> ApplyAsync(
        MessageCommand command, ProposalContext context, CancellationToken cancellationToken)
    {
        if (command.Answer)
        {
            await QuestionRules.AnswerAsync(
                database, context.UserId, context.Patient.Id, command.Id, command.Rewritten, context.Now,
                cancellationToken);
        }
        else
        {
            await QuestionRules.AskAsync(
                database, context.UserId, context.Patient.Id, new(command.Id, command.Rewritten), context.Now,
                cancellationToken);
        }

        return new(nameof(Question), command.Id);
    }

    private static bool IsAnswer(ToolCall call) =>
        RecordCareData.Choice<MessageKind>(call.Optional("kind")) == MessageKind.Answer;

    private async Task<Question> UnansweredAsync(
        Guid patientId, Guid questionId, CancellationToken cancellationToken)
    {
        var question = await database.Questions.AsNoTracking().SingleOrDefaultAsync(
            entity => entity.Id == questionId && entity.PatientId == patientId, cancellationToken)
            ?? throw ApiError.NotFound();
        return question.AnsweredAt is null ? question : throw RecordRules.Invalid("Esta dúvida já foi respondida.");
    }
}
