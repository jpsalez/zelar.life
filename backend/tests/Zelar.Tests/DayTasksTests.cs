using System.Globalization;
using System.Text.Json;
using Zelar.Api.Common;
using Zelar.Api.Modules.Plan;
using Zelar.Api.Modules.Records;

namespace Zelar.Tests;

public class DayTasksTests
{
    private const string SaoPaulo = "America/Sao_Paulo";
    private static readonly DateOnly Monday = new(2030, 1, 7);
    private static readonly Guid AuthorId = Guid.NewGuid();
    private readonly List<PlanItem> _items = [];
    private readonly List<CareRecord> _records = [];
    private int _planVersion;

    [Fact]
    public void Tres_dias_seguidos_batem_com_o_plano()
    {
        Add(Medication("Losartana", new FixedTimes(["08:00", "20:00"])));
        Add(Medication("Amoxicilina", new Interval(8, "22:00")));
        Add(Medication("Omeprazol", new FixedTimes(["12:00"])) with { Duration = new Period(Monday.AddDays(1)) });
        Add(Medication("Dipirona", new AsNeeded("Dor", 6, 4)));
        Add(Routine("Banho", new TimeWindow("23:00", "00:30")));
        Add(Routine("Caminhada", new FixedTime("10:00")) with { Recurrence = new Weekdays([1, 3]) });
        var now = At(Monday.AddDays(1), "12:00");

        string[] Lines(int day) =>
        [
            .. Generate(Monday.AddDays(day), now).Select(task =>
                $"{task.Time}{(task.WindowEnd is null ? "" : $"-{task.WindowEnd}")} {task.Title}"
                + (task.Late ? " atrasada" : "")),
        ];

        Assert.Equal(
            [
                "08:00 Losartana atrasada", "10:00 Caminhada atrasada", "12:00 Omeprazol atrasada",
                "20:00 Losartana atrasada", "22:00 Amoxicilina atrasada", "23:00-00:30 Banho atrasada",
                " Dipirona",
            ],
            Lines(0));
        Assert.Equal(
            [
                "06:00 Amoxicilina atrasada", "08:00 Losartana atrasada", "12:00 Omeprazol", "14:00 Amoxicilina",
                "20:00 Losartana", "22:00 Amoxicilina", "23:00-00:30 Banho", " Dipirona",
            ],
            Lines(1));
        Assert.Equal(
            [
                "06:00 Amoxicilina", "08:00 Losartana", "10:00 Caminhada", "14:00 Amoxicilina", "20:00 Losartana",
                "22:00 Amoxicilina", "23:00-00:30 Banho", " Dipirona",
            ],
            Lines(2));
    }

    [Fact]
    public void C2_4_Mudanca_vale_so_para_pendentes()
    {
        var item = Add(Medication("Losartana", new FixedTimes(["08:00", "20:00"])));
        Record(item, "08:00", title: "Losartana");
        Change(item, Medication("Losartana 100", new FixedTimes(["08:00", "21:00"])), At(Monday, "12:00"));
        var now = At(Monday, "13:00");

        var today = Generate(Monday, now);
        var tomorrow = Generate(Monday.AddDays(1), now);

        Assert.Equal(
            [("08:00", "Losartana", "done", 1), ("21:00", "Losartana 100", "pending", 2)],
            today.Select(task => (task.Time!, task.Title, task.Status, task.PlanVersion)));
        Assert.All(tomorrow, task => Assert.Equal("Losartana 100", task.Title));
    }

    [Fact]
    public void C2_4_Registro_de_horario_removido_continua()
    {
        var item = Add(Medication("Losartana", new FixedTimes(["08:00", "20:00"])) with { LateToleranceMinutes = 15 });
        var record = Record(item, "20:00", title: "Losartana antiga");
        Change(item, Medication("Losartana 100", new FixedTimes(["08:00"])), At(Monday, "12:00"));

        var tasks = Generate(Monday, At(Monday, "13:00"));

        Assert.Equal(["08:00", "20:00"], tasks.Select(task => task.Time));
        var removed = tasks[1];
        Assert.Equal(("Losartana antiga", "done", 15, false),
            (removed.Title, removed.Status, removed.LateToleranceMinutes, removed.Late));
        Assert.Equal(record.Id, removed.Record!.Id);
        Assert.Equal($"{item.Id}|2030-01-07|20:00", removed.Id);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Horario_removido_ignora_versao_futura_ou_substituida(bool superseded)
    {
        var item = Add(Medication("Losartana", new FixedTimes(["08:00", "20:00"])) with { LateToleranceMinutes = 15 });
        Record(item, "20:00");
        Change(item, Medication("Losartana", new FixedTimes(["08:00"])), At(Monday, "12:00"));
        Change(
            item, Medication("Losartana", new FixedTimes(["20:00"])) with { LateToleranceMinutes = 999 },
            At(Monday.AddDays(7), "00:00"));
        if (superseded)
        {
            item.Versions[^1].SupersededAt = At(Monday, "12:30");
        }

        var removed = Generate(Monday, At(Monday, "13:00"))[1];

        Assert.Equal(("20:00", 15, 1), (removed.Time, removed.LateToleranceMinutes, removed.PlanVersion));
    }

    [Fact]
    public void Horario_que_nenhuma_versao_tem_continua_mesmo_com_todas_substituidas()
    {
        var item = Add(Medication("Losartana", new FixedTimes(["08:00"])));
        item.Versions[0].SupersededAt = At(Monday, "00:00");
        Record(item, "10:00");

        Assert.Equal("10:00", Assert.Single(Generate(Monday, At(Monday, "13:00"))).Time);
    }

    [Fact]
    public void Maior_intervalo_minimo_aceito_nao_estoura()
    {
        var item = Add(Medication("Dipirona", new AsNeeded("Dor", 168, int.MaxValue)));
        var now = At(Monday, "12:00");
        Dose(item, now);

        var task = Assert.Single(Generate(Monday, now));

        Assert.Equal(now.AddHours(168), task.AsNeeded!.AvailableFrom);
        Assert.Equal(now.AddHours(-168), DayTasks.AsNeededSince(_items, now));
    }

    [Theory]
    [InlineData(PlanAction.Suspended)]
    [InlineData(PlanAction.Deleted)]
    public void Item_suspenso_ou_excluido_para_de_gerar_a_partir_da_vigencia(PlanAction action)
    {
        var data = Medication("Losartana", new FixedTimes(["08:00", "10:00", "20:00"]));
        var item = Add(data);
        var asNeeded = Add(Medication("Dipirona", new AsNeeded("Dor", 6, 4)));
        Record(item, "10:00");
        var needed = Medication("Dipirona", new AsNeeded("Dor", 6, 4));
        foreach (var (changed, current) in new[] { (item, data), (asNeeded, needed) })
        {
            // A exclusão guarda a situação anterior, que segue "ativo".
            Change(
                changed, current, At(Monday, "12:00"), action,
                action == PlanAction.Suspended ? PlanItemStatus.Suspended : PlanItemStatus.Active);
        }

        var today = Generate(Monday, At(Monday, "13:00"));

        Assert.Equal([("08:00", "pending", true), ("10:00", "done", false)],
            today.Select(task => (task.Time!, task.Status, task.Late)));
        Assert.Empty(Generate(Monday.AddDays(1), At(Monday, "13:00")));
    }

    [Fact]
    public void C2_5_Intervalo_atravessa_meia_noite()
    {
        var item = Add(Medication("Amoxicilina", new Interval(5, "22:00")));
        var now = At(Monday, "00:00");

        Assert.Empty(Generate(Monday.AddDays(-1), now));
        Assert.Equal(["22:00"], Generate(Monday, now).Select(task => task.Time));
        Assert.Equal(["03:00", "08:00", "13:00", "18:00", "23:00"],
            Generate(Monday.AddDays(1), now).Select(task => task.Time));
        Assert.Equal($"{item.Id}|2030-01-09|04:00", Generate(Monday.AddDays(2), now)[0].Id);
    }

    [Fact]
    public void C2_8_Se_necessario_conta_24h_corridas()
    {
        var item = Add(Medication("Dipirona", new AsNeeded("Dor", 6, 4)), At(Monday.AddDays(-2), "00:00"));
        var now = At(Monday, "12:00");
        Dose(item, At(Monday.AddDays(-1), "12:00"));
        Dose(item, At(Monday.AddDays(-1), "12:01"));
        Dose(item, At(Monday, "02:00"), RecordStatus.Partial);
        Dose(item, At(Monday, "09:00"), RecordStatus.NotDone);
        Dose(item, At(Monday, "10:00"), deleted: true);

        var task = Assert.Single(Generate(Monday, now));

        Assert.Equal($"{item.Id}|2030-01-07", task.Id);
        Assert.Equal((TaskKind.AsNeeded, "pending", false), (task.Kind, task.Status, task.Late));
        Assert.Equal(new AsNeededState(2, 4, 6, At(Monday, "08:00")), task.AsNeeded);
        Assert.Null(task.Record);
    }

    [Fact]
    public void C3_1_Atrasada_e_calculada()
    {
        var item = Add(Medication("Losartana", new FixedTimes(["08:00"])));
        var limit = At(Monday, "09:00");

        Assert.False(Assert.Single(Generate(Monday, limit)).Late);
        Assert.True(Assert.Single(Generate(Monday, limit.AddSeconds(1))).Late);
        Record(item, "08:00", RecordStatus.NotDone);
        var task = Assert.Single(Generate(Monday, limit.AddDays(1)));
        Assert.Equal(("notDone", false), (task.Status, task.Late));
    }

    [Theory]
    [InlineData(15, "08:15")]
    [InlineData(120, "10:00")]
    public void C3_3_Tolerancia_do_plano(int tolerance, string limit)
    {
        Add(Medication("Losartana", new FixedTimes(["08:00"])) with { LateToleranceMinutes = tolerance });

        Assert.False(Assert.Single(Generate(Monday, At(Monday, limit))).Late);
        var late = Assert.Single(Generate(Monday, At(Monday, limit).AddSeconds(1)));
        Assert.Equal((true, tolerance), (late.Late, late.LateToleranceMinutes));
    }

    [Fact]
    public void Janela_que_cruza_a_meia_noite_so_atrasa_no_dia_seguinte()
    {
        Add(Routine("Banho", new TimeWindow("23:00", "00:30")));
        var limit = At(Monday.AddDays(1), "01:00");

        var task = Assert.Single(Generate(Monday, limit));

        Assert.Equal(("23:00", "00:30", false), (task.Time, task.WindowEnd, task.Late));
        Assert.True(Assert.Single(Generate(Monday, limit.AddSeconds(1))).Late);
    }

    [Fact]
    public void Paciente_em_fuso_diferente_do_servidor()
    {
        Add(Medication("Losartana", new FixedTimes(["08:00"])), Utc("2030-01-01T00:00:00"));
        // 08:00 de segunda em Tóquio ainda é domingo, 23:00, em UTC.
        var limit = Utc("2030-01-07T00:00:00");

        Assert.False(Assert.Single(Generate(Monday, limit, "Asia/Tokyo")).Late);
        Assert.True(Assert.Single(Generate(Monday, limit.AddSeconds(1), "Asia/Tokyo")).Late);
    }

    [Fact]
    public void Hora_pulada_pelo_horario_de_verao_avanca_para_a_primeira_que_existe()
    {
        var date = new DateOnly(2018, 11, 4);
        Add(Medication("Losartana", new FixedTimes(["00:30"])), Utc("2018-11-01T00:00:00"));
        // 00:30 não existiu: vale 01:00 (03:00 UTC), mais 60 minutos.
        var limit = Utc("2018-11-04T04:00:00");

        var task = Assert.Single(Generate(date, limit));

        Assert.Equal(("00:30", false), (task.Time, task.Late));
        Assert.True(Assert.Single(Generate(date, limit.AddSeconds(1))).Late);
    }

    [Fact]
    public void Dose_com_duplicado_fica_feita_se_algum_registro_for_feito()
    {
        var item = Add(Medication("Losartana", new FixedTimes(["08:00"])) with { Route = MedicationRoute.Injectable });
        var duplicate = Record(item, "08:00", duplicate: true);
        var main = Record(item, "08:00", RecordStatus.Partial);

        var task = Assert.Single(Generate(Monday, At(Monday, "13:00")));

        Assert.Equal(("done", true), (task.Status, task.ProfessionalOnly));
        Assert.Equal(main.Id, task.Record!.Id);
        Assert.Equal(duplicate.Id, Assert.Single(task.OtherRecords).Id);
    }

    private static DateTimeOffset At(DateOnly date, string time) =>
        PatientTime.ToInstant(date, TimeOnly.Parse(time, CultureInfo.InvariantCulture), SaoPaulo);

    private static DateTimeOffset Utc(string instant) =>
        DateTimeOffset.Parse($"{instant}Z", CultureInfo.InvariantCulture);

    private static MedicationData Medication(string name, Schedule schedule) => new(
        name, "", MedicationForm.Tablet, 1, MedicationRoute.Oral, schedule, new EveryDay(), Condition.None,
        new Continuous(), 60);

    private static RoutineItemData Routine(string name, Timing timing) =>
        new(RoutineType.Bath, name, timing, new EveryDay(), 30);

    private PlanItem Add(PlanData data, DateTimeOffset? effectiveFrom = null)
    {
        var item = new PlanItem
        {
            PatientId = Guid.NewGuid(),
            Kind = data is MedicationData ? PlanItemKind.Medication : PlanItemKind.Routine,
            CreatedAt = effectiveFrom ?? At(Monday, "00:00"),
            CreatedByUserId = AuthorId,
        };
        _items.Add(item);
        Change(item, data, item.CreatedAt, PlanAction.Created);
        return item;
    }

    private void Change(
        PlanItem item, PlanData data, DateTimeOffset effectiveFrom, PlanAction action = PlanAction.Changed,
        PlanItemStatus status = PlanItemStatus.Active)
    {
        var local = TimeZoneInfo.ConvertTime(effectiveFrom, TimeZoneInfo.FindSystemTimeZoneById(SaoPaulo));
        item.Versions.Add(new PlanItemVersion
        {
            PlanItemId = item.Id,
            PlanVersion = ++_planVersion,
            EffectiveFrom = effectiveFrom,
            AnchorDate = data is MedicationData { Schedule: Interval }
                ? DateOnly.FromDateTime(local.DateTime)
                : null,
            AuthorUserId = AuthorId,
            CreatedAt = effectiveFrom,
            Action = action,
            Status = status,
            Data = JsonSerializer.Serialize<object>(data, ApiJson.Options),
        });
    }

    private CareRecord Record(
        PlanItem item, string time, RecordStatus status = RecordStatus.Done, string title = "Título",
        bool duplicate = false) =>
        Add(item, At(Monday, time), status, title, TimeOnly.Parse(time, CultureInfo.InvariantCulture), duplicate);

    /// <summary>Dose "se necessário", sem hora prevista.</summary>
    private void Dose(
        PlanItem item, DateTimeOffset at, RecordStatus status = RecordStatus.Done, bool deleted = false) =>
        Add(item, at, status, "Título", null, false).DeletedAt = deleted ? at : null;

    private CareRecord Add(
        PlanItem item, DateTimeOffset at, RecordStatus status, string title, TimeOnly? time, bool duplicate)
    {
        var record = new CareRecord
        {
            Id = Guid.CreateVersion7(),
            PatientId = item.PatientId,
            AuthorUserId = AuthorId,
            PlanItemId = item.Id,
            ScheduledDate = Monday,
            ScheduledTime = time,
            Type = RecordType.Medication,
            Title = title,
            Status = status,
            Data = """{"type": "medication"}""",
            At = at,
            CreatedAt = at,
            ReceivedAt = at.AddSeconds(_records.Count),
            UpdatedAt = at.AddSeconds(_records.Count),
            Via = AuditVia.Form,
            IsDuplicate = duplicate,
        };
        _records.Add(record);
        return record;
    }

    private CareTask[] Generate(DateOnly date, DateTimeOffset now, string timeZone = SaoPaulo) => DayTasks.Generate(
        _items, _records, new(new Dictionary<Guid, string> { [AuthorId] = "Carla" }, NoPhotos), date, timeZone, now);

    private static readonly ILookup<Guid, Guid> NoPhotos = Array.Empty<Guid>().ToLookup(id => id);
}
