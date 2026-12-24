using Zelar.Api.Modules.Team;

namespace Zelar.Api.Modules.Inbox;

public enum InboxAction
{
    Approve,
    Reject,
    ConfirmShift,
    DeclineShift,
    Reply,
    ConfirmChange,
    MarkImportant,
    Dismiss,
    View,
}

/// <summary>Os assuntos dos itens: o que, resolvido, os tira da caixa.</summary>
public static class SubjectTypes
{
    public const string Record = "record";
    public const string Dose = "dose";
    public const string Shift = "shift";
    public const string ShiftSeries = "shift_series";
    public const string ShiftNotice = "shift_notice";
    public const string ShiftRequest = "shift_request";
    public const string PlanVersion = "plan_version";
    public const string Question = "question";
    public const string Invitation = "invitation";
    public const string Membership = "membership";
    public const string CareSignal = "care_signal";
}

/// <summary>O que cada tipo de aviso é: pede ação de quem, é alerta, aonde leva.</summary>
public static class InboxRules
{
    /// <summary>O papel que o aviso pendente exige de quem vai agir; nulo nos informativos.</summary>
    public static Role? ActorOf(InboxKind kind) => kind switch
    {
        InboxKind.VolunteerRequested or InboxKind.Question or InboxKind.CareSignal => Role.Responsible,
        InboxKind.ShiftAssigned or InboxKind.ShiftChanged or InboxKind.MedicationChanged => Role.Caregiver,
        _ => null,
    };

    public static bool IsAlert(InboxKind kind) => kind is InboxKind.MedicationMissed or InboxKind.RecordToCheck
        or InboxKind.Incident or InboxKind.CareSignal;

    /// <summary>A primeira é a principal.</summary>
    public static InboxAction[] ActionsOf(InboxKind kind, IReadOnlyCollection<Role> roles)
    {
        if (ActorOf(kind) is { } actor && !roles.Contains(actor))
        {
            return [];
        }

        return kind switch
        {
            InboxKind.VolunteerRequested => [InboxAction.Approve, InboxAction.Reject],
            InboxKind.ShiftAssigned or InboxKind.ShiftChanged => [InboxAction.ConfirmShift, InboxAction.DeclineShift],
            InboxKind.Question => [InboxAction.Reply],
            InboxKind.MedicationChanged => [InboxAction.ConfirmChange, InboxAction.View],
            InboxKind.CareSignal => [InboxAction.MarkImportant, InboxAction.Dismiss],
            _ => [InboxAction.View],
        };
    }

    public static string LinkOf(string subjectType) => subjectType switch
    {
        SubjectTypes.Record or SubjectTypes.Dose => "/tarefas",
        SubjectTypes.Shift or SubjectTypes.ShiftSeries or SubjectTypes.ShiftNotice
            or SubjectTypes.ShiftRequest => "/escala",
        SubjectTypes.PlanVersion => "/plano",
        SubjectTypes.Invitation or SubjectTypes.Membership => "/familia",
        _ => "/caixa-de-entrada",
    };
}
