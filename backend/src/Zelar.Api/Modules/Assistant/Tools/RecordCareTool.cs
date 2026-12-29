using System.Text.Json;
using Zelar.Api.Common;
using Zelar.Api.Data;
using Zelar.Api.Modules.Patients;
using Zelar.Api.Modules.Plan;
using Zelar.Api.Modules.Records;

namespace Zelar.Api.Modules.Assistant.Tools;

/// <summary>Registra o cuidado relatado pelas mesmas regras das telas.</summary>
public class RecordCareTool(ZelarDbContext database, AgentWrites writes) : IAssistantTool
{
    private static readonly TimeSpan MidnightSlack = TimeSpan.FromHours(2);

    public string Name => "record_care";

    public string Description =>
        "Registra um cuidado que a pessoa contou ter acontecido (ou não). Grava na hora; ela pode desfazer.";

    public IReadOnlyDictionary<string, JsonElement> Parameters { get; } = new Dictionary<string, JsonElement>
    {
        ["taskId"] = ToolInput.Described(
            "O id da tarefa, de get_day_tasks; vazio para registro avulso e para remédio fora do plano."),
        ["medicationName"] = ToolInput.Described(
            "Só para remédio que não está no plano: o nome, como a pessoa disse. Vazio nos demais."),
        ["differentFromPlan"] = ToolInput.Schema(new
        {
            type = "string",
            @enum = new[] { "", "sim" },
            description = "\"sim\" só depois de a pessoa dizer que não é o remédio parecido do plano.",
        }),
        ["type"] = ToolInput.Schema(new { type = "string", @enum = ToolInput.RecordTypes.Keys }),
        ["at"] = ToolInput.Described("Quando aconteceu, AAAA-MM-DD HH:mm; vazio para agora."),
        ["status"] = ToolInput.Schema(new
        {
            type = "string",
            @enum = new[] { "done", "partial", "notDone", "notObserved" },
        }),
        ["reason"] = ToolInput.Described("O motivo dito pela pessoa; obrigatório fora de done. Em done, só o motivo do atraso."),
        ["note"] = ToolInput.Described("Observação, com as palavras da pessoa."),
        ["statedDose"] = ToolInput.Described(
            "A dose como a pessoa disse; vazio se não disse. Se deu menos e confirmou, use partial, deixe vazio e "
            + "conte no reason."),
        ["overLimitReason"] = ToolInput.Described(
            "Só para \"se necessário\" além do limite: a justificativa que a pessoa deu."),
        ["data"] = RecordCareData.Schema,
    };

    public Task<ToolOutcome> ExecuteAsync(ToolCall call, CancellationToken cancellationToken) =>
        writes.SaveAsync(call, Name, (writing, token) => WriteAsync(call, writing, token), cancellationToken);

    private async Task<Change> WriteAsync(ToolCall call, Writing writing, CancellationToken cancellationToken)
    {
        var type = ToolInput.RecordTypes.TryGetValue(call.Text("type"), out var known)
            ? known
            : throw RecordRules.Invalid();
        var at = call.Moment("at", writing.Patient.TimeZone) ?? writing.Now;
        var taskId = call.Optional("taskId");
        var dose = await DoseTextAsync(call, writing, type, taskId, at, cancellationToken);
        var unplanned = type == RecordType.Medication && taskId is null ? call.Optional("medicationName") : null;
        var status = RecordCareData.Choice<RecordStatus>(call.Optional("status")) ?? throw RecordRules.Invalid();
        var draft = new RecordDraft(
            writing.NewId, status, at, writing.Now, RecordCareData.Read(call, type, status, dose, unplanned),
            taskId, call.Optional("reason"), call.Optional("note"),
            OverLimitReason: call.Optional("overLimitReason"),
            ConfirmMedication: unplanned is not null && call.Optional("differentFromPlan") is "sim");
        var record = await RecordWriter.AddAsync(
            database, call.UserId, writing.Patient, writing.Roles, draft,
            new(null, FromOutbox: false, AuditVia.Assistant), writing.Now, cancellationToken);
        var late = await LateMinutesAsync(writing.Patient, record, taskId, cancellationToken);
        return new("create", nameof(CareRecord), record.Id, RecordWriter.Snapshot(record), LateMinutes: late);
    }

    /// <summary>
    /// Quanto o feito sem motivo passou do horário previsto (o fim, numa janela), quando além da tolerância.
    /// </summary>
    private async Task<int?> LateMinutesAsync(
        Patient patient, CareRecord record, string? taskId, CancellationToken cancellationToken)
    {
        if (record is not { Status: RecordStatus.Done, Reason: null, ScheduledDate: { } date } || taskId is null)
        {
            return null;
        }

        var item = await PlanQueries.ItemAsync(database, patient.Id, record.PlanItemId!.Value, cancellationToken);
        var start = PatientTime.ToInstant(date, TimeOnly.MinValue, patient.TimeZone);
        var dose = DayTasks.Doses([item], start, start.AddDays(1), patient.TimeZone)
            .FirstOrDefault(dose => dose.TaskId == taskId);
        return dose is null || record.At <= dose.Deadline
            ? null
            : (int)(record.At - dose.Deadline).TotalMinutes
                + PlanQueries.At(item, dose.At).LateToleranceMinutes!.Value;
    }

    /// <summary>O remédio do plano, ativo na hora e na dose dele; o fora do plano, na dose dita.</summary>
    /// <returns>A dose a gravar; vazia se não é remédio ou não foi dita.</returns>
    private async Task<string> DoseTextAsync(
        ToolCall call, Writing writing, RecordType type, string? taskId, DateTimeOffset at,
        CancellationToken cancellationToken)
    {
        if (taskId is null)
        {
            return type == RecordType.Medication && call.Optional("medicationName") is null
                ? throw RecordRules.Invalid(
                    "Use o taskId do remédio no plano, de get_day_tasks, ou o medicationName do que não está nele.")
                : call.Optional("statedDose") ?? "";
        }

        var (itemId, date, time) = RecordRules.ParseTaskId(taskId);
        var item = await PlanQueries.ItemAsync(database, writing.Patient.Id, itemId, cancellationToken);
        var instant = time is null ? at : PatientTime.ToInstant(date, time.Value, writing.Patient.TimeZone);
        // Outro dia, só a dose dada perto da hora dela, do outro lado da meia-noite.
        if (date != PatientTime.ToDate(at, writing.Patient.TimeZone)
            && (time is null || (instant - at).Duration() > MidnightSlack))
        {
            throw RecordRules.Invalid("Essa tarefa é de outro dia. Confira o dia e a hora com a pessoa.");
        }

        // A de um dia só vale mesmo adicionada depois da hora dela.
        var added = PlanRules.OnceDate(item) is null ? instant : PlanRules.Latest(item.Versions).EffectiveFrom;
        if (!DayTasks.IsActiveAt(item, added > instant ? added : instant))
        {
            throw RecordRules.Invalid("Este item não está ativo no plano nesse horário.");
        }

        if (PlanQueries.At(item, instant) is not MedicationData medication)
        {
            return "";
        }

        var stated = call.Optional("statedDose");
        return stated is null || DoseMatch.Matches(stated, medication)
            ? stated ?? medication.Strength
            : throw RecordRules.Invalid(
                $"A dose dita não bate com o plano ({PlanText.Title(medication)}: {PlanText.Describe(medication)}). "
                + "Pergunte à pessoa.");
    }
}
