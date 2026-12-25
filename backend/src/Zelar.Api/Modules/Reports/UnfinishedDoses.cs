using Zelar.Api.Modules.Records;

namespace Zelar.Api.Modules.Reports;

/// <summary>As doses e tarefas registradas sem serem feitas por inteiro, com o motivo.</summary>
public static class UnfinishedDoses
{
    public static IEnumerable<ReportItem> Items(ReportData data, IEnumerable<LoggedDose> doses, SourceBook book) =>
        doses.Where(dose => dose.Status is not (null or RecordStatus.Done)).Select(dose =>
        {
            var record = dose.Records[0];
            return new ReportItem(
                dose.At, RecordText.StatusAndReason(record), data.Names[record.AuthorUserId], book.Cite(record));
        });
}
