using Zelar.Api.Modules.Records;

namespace Zelar.Api.Modules.Reports;

/// <summary>As linhas que contam doses e tarefas, com o nome de cada uma nos dois relatórios.</summary>
public static class TaskSituations
{
    public static readonly (string Dose, string Task, Func<RecordStatus?, bool> Counts)[] All =
    [
        ("previstas", "Tarefas previstas", _ => true),
        ("feitas", "Tarefas feitas", status => status == RecordStatus.Done),
        ("parciais", "Tarefas feitas em parte", status => status == RecordStatus.Partial),
        ("não feitas", "Tarefas não feitas", status => status == RecordStatus.NotDone),
        ("não observadas", "Tarefas não observadas", status => status == RecordStatus.NotObserved),
        ("sem registro", "Tarefas sem registro", status => status is null),
    ];
}
