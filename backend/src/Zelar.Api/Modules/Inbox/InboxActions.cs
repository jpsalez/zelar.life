using Microsoft.EntityFrameworkCore;
using Zelar.Api.Common;
using Zelar.Api.Data;
using Zelar.Api.Modules.Plan;
using Zelar.Api.Modules.Shifts;
using Zelar.Api.Modules.Shopping;

namespace Zelar.Api.Modules.Inbox;

/// <summary>As ações ao lado do item. A regra, a trava e a permissão são as do módulo dono do assunto.</summary>
public static class InboxActions
{
    private static readonly TimeSpan UndoWindow = TimeSpan.FromMinutes(1);

    public static async Task<InboxItemResponse> PerformAsync(
        ZelarDbContext database, Guid userId, Guid itemId, InboxActionRequest request, DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        var (item, roles) = await InboxQueries.FindAsync(database, userId, itemId, cancellationToken);
        if (!InboxRules.ActionsOf(item.Kind, item.Pending, roles).Contains(request.Action))
        {
            throw NotAvailable();
        }

        var done = $"Você {DoneBy(request.Action)} às ";
        // Resolvido por outro caminho, o item só aceita o reenvio da própria ação.
        if (item.ResolvedAt is not null && item.Outcome?.StartsWith(done, StringComparison.Ordinal) != true)
        {
            throw NotAvailable();
        }

        // O reenvio não executa de novo; a resposta a uma dúvida segue, para recusar um texto diferente.
        if (item.ResolvedAt is not null && request.Action != InboxAction.Reply)
        {
            return InboxQueries.Response(item, roles, now);
        }

        // Marcado antes, o desfecho vai na mesma transação da ação.
        item.ResolvedAt ??= now;
        item.Outcome ??= done + await TimeAsync(database, item.PatientId, now, cancellationToken);
        await DispatchAsync(database, userId, item, request, now, cancellationToken);
        // Sem desfecho gravado, outra pessoa chegou antes.
        await database.Entry(item).ReloadAsync(cancellationToken);
        return item.Outcome is null ? throw NotAvailable() : InboxQueries.Response(item, roles, now);
    }

    /// <summary>Só a resposta a um "Me prontifico" se desfaz, e por pouco tempo.</summary>
    public static async Task<InboxItemResponse> UndoAsync(
        ZelarDbContext database, Guid userId, Guid itemId, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var (item, roles) = await InboxQueries.FindAsync(database, userId, itemId, cancellationToken);
        if (item.Kind != InboxKind.VolunteerRequested)
        {
            throw NotAvailable();
        }

        if (item.ResolvedAt is { } resolvedAt)
        {
            if (item.Outcome is null || now - resolvedAt > UndoWindow)
            {
                throw ShiftRequestWriter.UndoExpired();
            }

            await ShiftRequestWriter.ReopenAsync(
                database, userId, item.PatientId, Guid.Parse(item.SubjectId), now, cancellationToken);
            await database.Entry(item).ReloadAsync(cancellationToken);
        }

        return InboxQueries.Response(item, roles, now);
    }

    private static string DoneBy(InboxAction action) => action switch
    {
        InboxAction.Approve => "aprovou",
        InboxAction.Reject => "recusou",
        InboxAction.ConfirmShift => "confirmou",
        InboxAction.ConfirmFollowing => "confirmou este e os seguintes",
        InboxAction.DeclineShift => "avisou que não pode",
        InboxAction.Reply => "respondeu",
        InboxAction.ConfirmChange => "confirmou que viu",
        InboxAction.MarkImportant => "marcou como importante",
        InboxAction.Dismiss => "dispensou",
        InboxAction.Volunteer => "se prontificou",
        InboxAction.Buy => "assumiu",
        InboxAction.Arrived => "marcou que chegou",
        InboxAction.Checked => "conferiu",
        _ => throw NotAvailable(),
    };

    private static Task DispatchAsync(
        ZelarDbContext database, Guid userId, InboxItem item, InboxActionRequest request, DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        if (request.Action == InboxAction.Volunteer)
        {
            return VolunteerAsync(database, userId, item, now, cancellationToken);
        }

        var (patientId, subjectId) = (item.PatientId, Guid.Parse(item.SubjectId));
        var isSeries = item.SubjectType == SubjectTypes.ShiftSeries;
        return request.Action switch
        {
            InboxAction.Approve or InboxAction.Reject => ShiftRequestWriter.AnswerAsync(
                database, userId, patientId, subjectId,
                new(request.Action == InboxAction.Approve, request.Text), now, cancellationToken),
            InboxAction.ConfirmShift when isSeries => ShiftAnswers.ConfirmSeriesAsync(
                database, userId, patientId, subjectId, now, cancellationToken),
            InboxAction.ConfirmShift => ShiftAnswers.ConfirmAsync(
                database, userId, patientId, subjectId, now, cancellationToken),
            InboxAction.ConfirmFollowing => ShiftAnswers.ConfirmAsync(
                database, userId, patientId, subjectId, now, cancellationToken, Scope.Following),
            InboxAction.DeclineShift when isSeries => ShiftAnswers.DeclineSeriesAsync(
                database, userId, patientId, subjectId, request.Text, now, cancellationToken),
            InboxAction.DeclineShift => ShiftAnswers.DeclineAsync(
                database, userId, patientId, subjectId, Scope.This, request.Text, now, cancellationToken),
            InboxAction.Reply => QuestionRules.AnswerAsync(
                database, userId, patientId, subjectId, request.Text, now, cancellationToken),
            InboxAction.ConfirmChange => PlanChanges.ConfirmAsync(
                database, userId, patientId, subjectId, now, fromOutbox: false, cancellationToken),
            InboxAction.MarkImportant => CareSignalRules.DecideAsync(
                database, userId, patientId, subjectId, CareSignalDecision.Important, now, cancellationToken),
            InboxAction.Dismiss => CareSignalRules.DecideAsync(
                database, userId, patientId, subjectId, CareSignalDecision.Dismissed, now, cancellationToken),
            InboxAction.Buy => ShoppingWriter.ActAsync(
                database, userId, patientId, new(subjectId, SupplyAction.Claim, now), fromOutbox: false, now,
                cancellationToken),
            InboxAction.Arrived => ShoppingWriter.ActAsync(
                database, userId, patientId, new(subjectId, SupplyAction.Complete, now), fromOutbox: false, now,
                cancellationToken),
            InboxAction.Checked => CheckAsync(database, item, now, cancellationToken),
            _ => throw NotAvailable(),
        };
    }

    /// <summary>Conferido por um responsável, o aviso sai da caixa dos outros também.</summary>
    private static async Task CheckAsync(
        ZelarDbContext database, InboxItem item, DateTimeOffset now, CancellationToken cancellationToken)
    {
        await Notifier.CheckedAsync(database, [item.DedupKey], now, cancellationToken);
        await database.SaveChangesAsync(cancellationToken);
    }

    /// <summary>Pede o vago que começa na hora do aviso; o id do item torna o reenvio o mesmo pedido.</summary>
    private static async Task VolunteerAsync(
        ZelarDbContext database, Guid userId, InboxItem item, DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        var period = await ScheduleQueries.VacancyAsync(
            database, item.PatientId, ShiftNotices.VacancyStart(item.SubjectId), now, cancellationToken);
        var (_, created) = await ShiftRequestWriter.VolunteerAsync(
            database, userId, item.PatientId, new(item.Id, period.Start, period.End), now, cancellationToken);
        // Pedido já feito pela Escala: nada foi gravado, mas o desfecho do aviso precisa ser.
        if (!created)
        {
            await database.SaveChangesAsync(cancellationToken);
        }
    }

    private static async Task<string> TimeAsync(
        ZelarDbContext database, Guid patientId, DateTimeOffset now, CancellationToken cancellationToken)
    {
        // Só o fuso: o paciente lido aqui, antes da trava, voltaria desatualizado a quem o travar.
        var timeZone = await database.Patients
            .Where(patient => patient.Id == patientId)
            .Select(patient => patient.TimeZone)
            .SingleAsync(cancellationToken);
        return PatientTime.Clock(now, timeZone);
    }

    private static ApiError NotAvailable() =>
        new(409, "action_not_available", "Esta ação não está disponível para este aviso.");
}
