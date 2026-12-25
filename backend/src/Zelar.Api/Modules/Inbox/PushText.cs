namespace Zelar.Api.Modules.Inbox;

/// <summary>
/// O que aparece na tela bloqueada: só o tipo do aviso e o apelido do paciente. O título e o detalhe do item podem
/// ter nome de remédio ou texto livre e nunca entram aqui.
/// </summary>
public static class PushText
{
    public static string Of(InboxKind kind, bool pending, string nickname) => $"{Subject(kind, pending)}: {nickname}";

    private static string Subject(InboxKind kind, bool pending) => kind switch
    {
        InboxKind.RequestAnswered => "Pedido respondido",
        InboxKind.VolunteerRequested => "Pedido de plantão",
        InboxKind.ShiftAssigned => "Plantão escalado",
        InboxKind.ShiftChanged => "Plantão alterado",
        InboxKind.ShiftOffSchedule => "Plantão fora da escala",
        InboxKind.Question => "Nova dúvida",
        InboxKind.QuestionAnswered => "Dúvida respondida",
        InboxKind.PlanChanged => "Plano alterado",
        InboxKind.MedicationChanged => "Mudança de remédio",
        InboxKind.Incident => "Nova ocorrência",
        InboxKind.PrivateNote => "Novo relato",
        InboxKind.FamilyJoined or InboxKind.FamilyChanged => "Mudança na equipe",
        InboxKind.MedicationMissed => "Aviso sobre um remédio",
        InboxKind.RecordToCheck => "Registro para conferir",
        InboxKind.CareSignal => "Aviso para avaliar",
        InboxKind.DoseReminder => "Hora do remédio",
        InboxKind.LateMedication => "Remédio atrasado",
        InboxKind.LateRoutine => "Tarefa atrasada",
        InboxKind.LateVitals => "Medição atrasada",
        InboxKind.ShiftReminder => "Plantão em breve",
        InboxKind.ShiftUnconfirmed => "Plantão sem confirmação",
        InboxKind.LateShiftStart => "Plantão não iniciado",
        InboxKind.ShiftVacant => "Turno vago",
        InboxKind.SupplyItem => "Item urgente na Reposição",
        // A que chega já encerrada só informa.
        InboxKind.Emergency => pending ? "Emergência" : "Emergência encerrada",
        // O resumo fica só na Caixa, e o grupo de atrasos só existe na leitura.
        _ => throw new ArgumentOutOfRangeException(nameof(kind)),
    };
}
