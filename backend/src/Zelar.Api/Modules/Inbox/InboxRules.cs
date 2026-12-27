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
    Volunteer,
    StartShift,
    ConfirmFollowing,
    Buy,
    Arrived,
    Checked,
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
    public const string ShiftStart = "shift_start";
    public const string ShiftVacancy = "shift_vacancy";
    public const string DailySummary = "daily_summary";
    public const string Emergency = "emergency";
    public const string Account = "account";
    public const string Supply = "supply";
}

/// <summary>O que cada tipo de aviso é: pede ação de quem, é alerta, aonde leva.</summary>
public static class InboxRules
{
    /// <summary>O papel que o aviso pendente exige de quem vai agir; nulo nos informativos.</summary>
    public static Role? ActorOf(InboxKind kind) => kind switch
    {
        InboxKind.VolunteerRequested or InboxKind.Question or InboxKind.CareSignal or InboxKind.RecordToCheck =>
            Role.Responsible,
        InboxKind.ShiftAssigned or InboxKind.ShiftChanged or InboxKind.MedicationChanged
            or InboxKind.ShiftUnconfirmed or InboxKind.LateShiftStart => Role.Caregiver,
        _ => null,
    };

    /// <summary>Quem só é informado, como o responsável do turno não iniciado, diz isso no próprio aviso.</summary>
    public static bool IsPending(InboxKind kind) =>
        ActorOf(kind) is not null || IsLateDose(kind) || kind == InboxKind.Emergency;

    public static bool IsLateDose(InboxKind kind) =>
        kind is InboxKind.LateMedication or InboxKind.LateRoutine or InboxKind.LateVitals;

    public static bool IsAlert(InboxKind kind) => kind is InboxKind.MedicationMissed or InboxKind.RecordToCheck
        or InboxKind.Incident or InboxKind.CareSignal or InboxKind.LateShiftStart or InboxKind.Emergency
        || IsLateDose(kind);

    /// <summary>A primeira é a principal. <see cref="InboxAction.StartShift"/> e "Ver" são do app.</summary>
    public static InboxAction[] ActionsOf(InboxKind kind, bool pending, IReadOnlyCollection<Role> roles)
    {
        // Os atrasos não têm botão.
        if (IsLateDose(kind))
        {
            return [];
        }

        if (kind == InboxKind.ShiftVacant)
        {
            return [InboxAction.Volunteer, InboxAction.View];
        }

        // Nestes, o mesmo aviso só informa quem não é o escalado.
        if (kind is InboxKind.ShiftUnconfirmed or InboxKind.LateShiftStart && !pending)
        {
            return [InboxAction.View];
        }

        if (ActorOf(kind) is { } actor && !roles.Contains(actor))
        {
            return [];
        }

        return kind switch
        {
            InboxKind.VolunteerRequested => [InboxAction.Approve, InboxAction.Reject],
            InboxKind.ShiftAssigned or InboxKind.ShiftChanged => [InboxAction.ConfirmShift, InboxAction.DeclineShift],
            // A última só é oferecida no dia de uma série.
            InboxKind.ShiftUnconfirmed =>
                [InboxAction.ConfirmShift, InboxAction.DeclineShift, InboxAction.ConfirmFollowing],
            InboxKind.ShiftReminder or InboxKind.LateShiftStart => [InboxAction.StartShift, InboxAction.View],
            InboxKind.Question => [InboxAction.Reply],
            InboxKind.MedicationChanged => [InboxAction.ConfirmChange, InboxAction.View],
            InboxKind.CareSignal => [InboxAction.MarkImportant, InboxAction.Dismiss],
            InboxKind.RecordToCheck => [InboxAction.View, InboxAction.Checked],
            InboxKind.SupplyItem => [InboxAction.Buy, InboxAction.Arrived],
            _ => [InboxAction.View],
        };
    }

    /// <summary>Cada resumo do dia e cada emergência ficam à parte.</summary>
    public static bool Groups(InboxKind kind) => kind is not (InboxKind.DailySummary or InboxKind.Emergency);

    public static string LinkOf(string subjectType) => subjectType switch
    {
        SubjectTypes.Record or SubjectTypes.Dose or SubjectTypes.DailySummary => "/tarefas",
        SubjectTypes.Shift or SubjectTypes.ShiftSeries or SubjectTypes.ShiftNotice
            or SubjectTypes.ShiftRequest or SubjectTypes.ShiftStart or SubjectTypes.ShiftVacancy => "/escala",
        SubjectTypes.PlanVersion => "/plano",
        SubjectTypes.Invitation or SubjectTypes.Membership => "/familia",
        SubjectTypes.Supply => "/reposicao",
        _ => "/caixa-de-entrada",
    };
}
