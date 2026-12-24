namespace Zelar.Api.Modules.Inbox;

/// <summary>Os valores de <c>InboxKind</c> da spec 05 que o servidor já gera.</summary>
public enum InboxKind
{
    RequestAnswered,
    VolunteerRequested,
    ShiftAssigned,
    ShiftChanged,
    ShiftOffSchedule,
    Question,
    QuestionAnswered,
    PlanChanged,
    MedicationChanged,
    Incident,
    FamilyJoined,
    FamilyChanged,
    MedicationMissed,
    RecordToCheck,
    CareSignal,
    DoseReminder,
    LateMedication,
    LateRoutine,
    LateVitals,
    /// <summary>Só na leitura: os atrasos agrupados.</summary>
    LateGroup,
    ShiftReminder,
    ShiftUnconfirmed,
    LateShiftStart,
    ShiftVacant,
    DailySummary,
    Emergency,
}

/// <summary>Uma linha por destinatário.</summary>
public class InboxItem
{
    public Guid Id { get; init; } = Guid.CreateVersion7();
    public required Guid RecipientUserId { get; init; }
    public required Guid PatientId { get; init; }
    public required InboxKind Kind { get; init; }

    /// <summary>O assunto que, resolvido, tira o item.</summary>
    public required string SubjectType { get; init; }
    public required string SubjectId { get; init; }
    public required string Title { get; init; }
    public required string Detail { get; init; }
    public required string Link { get; init; }
    public required DateTimeOffset HappenedAt { get; init; }
    public required DateTimeOffset CreatedAt { get; init; }
    public DateTimeOffset? ReadAt { get; set; }
    public DateTimeOffset? ResolvedAt { get; set; }
    public required bool Pending { get; init; }
    public required bool Alert { get; init; }

    /// <summary>O que o dono fez pelo item, como "Você aprovou às 10:02".</summary>
    public string? Outcome { get; set; }
    public required string DedupKey { get; init; }
}

public enum DeliveryChannel
{
    Push,
    Sms,
    Email,
}

public enum DeliveryStatus
{
    Queued,
    Sent,
    Failed,
    Canceled,
}

/// <summary>Um envio de um item para fora do app; quem cria e envia é a tarefa 4.4.</summary>
public class Delivery
{
    public Guid Id { get; init; } = Guid.CreateVersion7();
    public required Guid InboxItemId { get; init; }
    public required DeliveryChannel Channel { get; init; }
    public Guid? DeviceId { get; init; }
    public DeliveryStatus Status { get; set; }
    public int Attempts { get; set; }
    public required DateTimeOffset NextAttemptAt { get; set; }
    public DateTimeOffset? SentAt { get; set; }
    public string? Error { get; set; }
}

/// <summary>Dúvida ou sugestão ao responsável (contrato 2.2).</summary>
public class Question
{
    /// <summary>Vem do aparelho.</summary>
    public required Guid Id { get; init; }
    public required Guid PatientId { get; init; }
    public required Guid AuthorUserId { get; init; }
    public required string Text { get; init; }
    public required DateTimeOffset CreatedAt { get; init; }
    public string? AnswerText { get; set; }
    public Guid? AnsweredByUserId { get; set; }
    public DateTimeOffset? AnsweredAt { get; set; }
}

public enum CareSignalKind
{
    MedicationMissed,
    MealMissed,
    Symptom,
}

public enum CareSignalDecision
{
    Important,
    Dismissed,
}

/// <summary>Algo repetido que o responsável decide se é importante; quem cria é a tarefa 5.5.</summary>
public class CareSignal
{
    public Guid Id { get; init; } = Guid.CreateVersion7();
    public required Guid PatientId { get; init; }
    public required CareSignalKind Kind { get; init; }
    public required string SubjectKey { get; init; }
    public required DateOnly WindowEnd { get; init; }

    /// <summary>Os ids dos registros que o formaram.</summary>
    public required Guid[] Evidence { get; init; }
    public CareSignalDecision? Decision { get; set; }
    public Guid? DecidedByUserId { get; set; }
    public DateTimeOffset? DecidedAt { get; set; }
}
