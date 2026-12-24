using System.Text.Json;
using Zelar.Api.Common;
using Zelar.Api.Modules.Assistant.Tools;
using Zelar.Api.Modules.Plan;
using Zelar.Api.Modules.Records;

namespace Zelar.Api.Modules.Assistant;

/// <summary>
/// Um remédio lido da receita, no formato do formulário do plano. O que não foi lido, ou que o plano não aceitaria,
/// vem vazio (texto "", número 0, lista vazia ou nulo) para a pessoa preencher.
/// </summary>
public record PrescriptionMedication(
    string Name, string Strength, MedicationForm? Form, double? Amount, MedicationRoute? Route, Schedule Schedule,
    Days? Days, Condition? Condition, Duration? Duration, string? PrescribedBy, string? Notes)
{
    // Uma receita não passa disso; cortar em silêncio esconderia remédios.
    private const int MaxMedications = 30;

    /// <returns>Nulo se a resposta não veio no formato pedido ou traz itens demais.</returns>
    public static PrescriptionMedication[]? Read(string response, DateOnly today)
    {
        try
        {
            var medications = JsonSerializer.Deserialize<Reading>(response, ApiJson.Options)?.Medications;
            var items = medications?
                .OfType<Dictionary<string, string>>()
                .Where(fields => !fields.Values.All(string.IsNullOrWhiteSpace))
                .Select(fields => Checked(From(fields, today)))
                .ToArray();
            return items?.Length > MaxMedications ? null : items;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static PrescriptionMedication From(Dictionary<string, string> fields, DateOnly today)
    {
        string? Text(string name) => fields.GetValueOrDefault(name)?.Trim() is { Length: > 0 } text ? text : null;
        return new(
            Text("name") ?? "",
            Text("strength") ?? "",
            Readable(() => RecordCareData.Choice<MedicationForm>(Text("form"))),
            Readable(() => PlanFields.Number(Text("amount"))),
            Readable(() => RecordCareData.Choice<MedicationRoute>(Text("route"))),
            ScheduleOf(Text),
            Text("weekdays") is null && Text("everyNDays") is null
                ? null
                : Readable(() => PlanFields.Days(Text, current: null, today)),
            Readable(() => RecordCareData.Choice<Condition>(Text("condition"))),
            Text("until") switch
            {
                null => null,
                PlanFields.NoEnd => new Continuous(),
                var until => Readable(() => new Period(RecordRules.ParseDate(until))),
            },
            Text("prescribedBy"),
            Text("notes"));
    }

    /// <summary>
    /// Campo a campo, para um número ilegível não levar junto os outros. Qualquer sinal de "se necessário" prevalece
    /// sobre horários: um "de 8 em 8 horas se dor" é o intervalo mínimo, e não uma dose marcada.
    /// </summary>
    private static Schedule ScheduleOf(Func<string, string?> text)
    {
        int Whole(string name) => Readable(() => PlanFields.Whole(text(name))) ?? 0;
        if ((text("asNeededReason") ?? text("minIntervalHours") ?? text("maxPerDay")) is not null)
        {
            return new AsNeeded(
                text("asNeededReason") ?? "",
                Readable(() => PlanFields.Number(text("minIntervalHours") ?? text("everyHours"))) ?? 0,
                Whole("maxPerDay"));
        }

        if (text("times") is { } times)
        {
            return new FixedTimes(PlanFields.List(times));
        }

        return (text("everyHours") ?? text("startsAt")) is null
            ? new FixedTimes([])
            : new Interval(Whole("everyHours"), text("startsAt") ?? "");
    }

    private static T? Readable<T>(Func<T> read)
    {
        try
        {
            return read();
        }
        catch (ApiError)
        {
            return default;
        }
    }

    /// <summary>Passa o item pelas regras do plano e esvazia o que elas recusam.</summary>
    private static PrescriptionMedication Checked(PrescriptionMedication read)
    {
        // Os substitutos do que falta só servem para validar o resto.
        var data = (MedicationData)PlanRules.Normalize(new MedicationData(
            read.Name, read.Strength, read.Form ?? MedicationForm.Tablet, read.Amount ?? 0,
            read.Route ?? MedicationRoute.Oral, read.Schedule, read.Days ?? new EveryDay(),
            read.Condition ?? Plan.Condition.None, read.Duration ?? new Continuous(),
            PrescribedBy: read.PrescribedBy, Notes: read.Notes));
        var errors = PlanRules.Validate(data);
        bool Refused(string field) => errors.ContainsKey($"input.{field}");
        return read with
        {
            Name = Refused("name") ? "" : data.Name,
            Strength = Refused("strength") ? "" : data.Strength,
            Amount = Refused("amount") ? null : read.Amount,
            Schedule = data.Schedule switch
            {
                FixedTimes when Refused("schedule.times") => new FixedTimes([]),
                Interval interval => new Interval(
                    Refused("schedule.everyHours") ? 0 : interval.EveryHours,
                    Refused("schedule.startsAt") ? "" : interval.StartsAt),
                AsNeeded asNeeded => new AsNeeded(
                    Refused("schedule.reason") ? "" : asNeeded.Reason,
                    Refused("schedule.minIntervalHours") ? 0 : asNeeded.MinIntervalHours,
                    Refused("schedule.maxPerDay") ? 0 : asNeeded.MaxPerDay),
                var schedule => schedule,
            },
            Days = Refused("days") ? null : read.Days,
            PrescribedBy = Refused("prescribedBy") ? null : data.PrescribedBy,
            Notes = Refused("notes") ? null : data.Notes,
        };
    }

    private sealed record Reading(Dictionary<string, string>[] Medications);
}
