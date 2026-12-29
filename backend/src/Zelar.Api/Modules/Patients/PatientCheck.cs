namespace Zelar.Api.Modules.Patients;

/// <summary>
/// Quando as tarefas agendadas precisam olhar o paciente de novo. Qualquer mudança nele traz a hora para já, por
/// gatilho do banco (migração PatientChanges), na mesma transação. À parte de <see cref="Patient"/> para não mudar a
/// versão dele.
/// </summary>
public class PatientCheck
{
    public required Guid PatientId { get; init; }
    public required DateTimeOffset DueAt { get; init; }
}
