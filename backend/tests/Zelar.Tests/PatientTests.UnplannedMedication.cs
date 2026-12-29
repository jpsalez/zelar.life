using System.Net;
using System.Text.Json.Nodes;

namespace Zelar.Tests;

/// <summary>O remédio dado que não está no plano (contrato 3.12).</summary>
public sealed partial class PatientTests
{
    [Fact]
    public async Task C3_12_Remedio_fora_do_plano_guarda_o_nome_e_avisa_o_responsavel()
    {
        var team = await TeamAsync();

        await AssertErrorAsync(
            await PostRecordAsync(team.Caregiver, team.PatientId, NewUnplanned(" ")),
            HttpStatusCode.BadRequest, "validation");
        await ReadAsync(await PostRecordAsync(team.Caregiver, team.PatientId, NewUnplanned("Dipirona")));

        var extra = Assert.Single((await GetExtraAsync(team.Owner, team.PatientId)).AsArray())!;
        Assert.Equal("Dipirona", Text(extra, "taskTitle"));
        Assert.Equal("500 mg", Text(extra["record"]!["data"]!, "dose"));
        var notice = Assert.Single(await InboxAsync(team.Owner));
        Assert.Equal(("Remédio fora do plano", "Dipirona"), (Text(notice, "title"), Text(notice, "detail")));
        Assert.Empty(await InboxAsync(team.Caregiver));
    }

    [Fact]
    public async Task C3_12_Remedio_do_plano_registrado_por_fora_pede_confirmacao()
    {
        var team = await TeamAsync();
        await AddItemAsync(
            team.Owner, team.PatientId, "medications", NewMedication("Losartana potássica", "50 mg"));
        var draft = NewUnplanned("losartana 50mg");

        await AssertErrorAsync(
            await PostRecordAsync(team.Caregiver, team.PatientId, draft),
            HttpStatusCode.Conflict, "medication_to_confirm");
        draft["confirmMedication"] = true;

        await ReadAsync(await PostRecordAsync(team.Caregiver, team.PatientId, draft));

        var titles = (await InboxAsync(team.Owner)).Select(item => Text(item, "title"));
        Assert.Contains("Remédio parecido com um do plano, registrado por fora", titles);
    }

    [Fact]
    public async Task C3_12_Remedio_das_alergias_pede_confirmacao_e_a_correcao_do_nome_avisa()
    {
        var team = await TeamAsync();
        await SetAllergyAsync(team.Owner, team.PatientId, "Dipirona");
        await AssertErrorAsync(
            await PostRecordAsync(team.Caregiver, team.PatientId, NewUnplanned("Dipirona")),
            HttpStatusCode.Conflict, "medication_to_confirm");
        var record = await ReadAsync(
            await PostRecordAsync(team.Caregiver, team.PatientId, NewUnplanned("Dipirna")));
        var change = NewChange(record);
        change["data"]!["name"] = "Dipirona";

        var corrected = await ReadAsync(await PutRecordAsync(team.Caregiver, team.PatientId, record, change));

        var notice = Assert.Single(await InboxAsync(team.Owner));
        Assert.Equal(("Dado um remédio das alergias", "Dipirona"), (Text(notice, "title"), Text(notice, "detail")));

        // Corrigir só a hora não tira da caixa o aviso que o responsável ainda não viu.
        var later = NewChange(corrected);
        later["at"] = _clock.Now.AddMinutes(-10);
        await ReadAsync(await PutRecordAsync(team.Caregiver, team.PatientId, corrected, later));
        var kept = Assert.Single(await InboxAsync(team.Owner));
        Assert.Equal(Id(notice), Id(kept));
        Assert.Null(kept["resolvedAt"]);
    }

    [Fact]
    public async Task C3_12_Assistente_registra_o_fora_do_plano_e_aponta_a_alergia()
    {
        var team = await TeamAsync();
        await MedicationTaskAsync(team.Owner, team.PatientId);
        await SetAllergyAsync(team.Owner, team.PatientId, "Dipirona");

        var given = await RunToolAsync(
            team.Caregiver, team.PatientId, "record_care",
            CareInput("medication", statedDose: "20 gotas", medicationName: "Dipirona"));
        var planned = await RunToolAsync(
            team.Caregiver, team.PatientId, "record_care", CareInput("medication", medicationName: "Losartana"));
        var different = await RunToolAsync(
            team.Caregiver, team.PatientId, "record_care",
            CareInput("medication", medicationName: "Losartana HCT", differentFromPlan: "sim"));

        var card = Assert.Single(given.Reply["saved"]!.AsArray())!;
        Assert.Equal("Dipirona", Text(card, "title"));
        Assert.Contains("fora do plano · 20 gotas", Text(card, "detail"));
        Assert.Contains("alergia a Dipirona", given.Result);
        Assert.True(planned.IsError);
        Assert.Contains("O plano tem Losartana 50 mg", planned.Result);
        Assert.False(different.IsError, different.Result);
        Assert.Equal(2, await CountRecordsAsync());
    }

    [Fact]
    public async Task C3_12_Dose_do_plano_pede_confirmacao_quando_um_parecido_foi_dado_por_fora()
    {
        var team = await TeamAsync();
        var taskId = await MedicationTaskAsync(team.Owner, team.PatientId);
        var given = NewUnplanned("Losartana gotas");
        given["confirmMedication"] = true;
        var unplanned = await ReadAsync(await PostRecordAsync(team.Caregiver, team.PatientId, given));
        var dose = NewDose(taskId);

        var refused = await PostRecordAsync(team.Caregiver, team.PatientId, dose);
        var problem = JsonNode.Parse(await refused.Content.ReadAsStringAsync(Cancellation))!;
        Assert.Equal((HttpStatusCode.Conflict, "medication_to_confirm"), (refused.StatusCode, Text(problem, "code")));
        Assert.Contains("Losartana gotas já foi registrado fora do plano, em ", Text(problem, "detail"));

        // Confirmar uma conferência não responde pela outra.
        dose["confirmDuplicate"] = true;
        await AssertErrorAsync(
            await PostRecordAsync(team.Caregiver, team.PatientId, dose),
            HttpStatusCode.Conflict, "medication_to_confirm");

        // O não feito não repete dose, e o desfeito não conta mais.
        var skipped = NewDose(taskId, "notDone");
        skipped["reason"] = "Recusou";
        var undone = await ReadAsync(await PostRecordAsync(team.Caregiver, team.PatientId, skipped));
        await UndoRecordAsync(team.Caregiver, team.PatientId, undone, _clock.Now);
        await UndoRecordAsync(team.Caregiver, team.PatientId, unplanned, _clock.Now);
        await ReadAsync(await PostRecordAsync(team.Caregiver, team.PatientId, dose));
    }

    [Fact]
    public async Task C3_12_Dose_do_plano_confirmada_ou_pelo_assistente_entra_com_o_parecido_a_vista()
    {
        BeforeTheEveningDose();
        var team = await TeamAsync();
        var taskId = await MedicationTaskAsync(team.Owner, team.PatientId);
        var given = NewUnplanned("Losartana gotas");
        given["confirmMedication"] = true;
        await ReadAsync(await PostRecordAsync(team.Caregiver, team.PatientId, given));

        var dose = NewDose(taskId);
        dose["confirmMedication"] = true;

        var confirmed = await ReadAsync(await PostRecordAsync(team.Caregiver, team.PatientId, dose));
        await UndoRecordAsync(team.Caregiver, team.PatientId, confirmed, _clock.Now);
        var told = await RunToolAsync(
            team.Caregiver, team.PatientId, "record_care", CareInput("medication", taskId));

        Assert.False(told.IsError, told.Result);
        Assert.Contains("Confira a dose: Losartana gotas já foi registrado fora do plano", told.Result);
    }

    [Fact]
    public async Task C3_12_Fora_do_plano_entra_no_resumo_da_passagem()
    {
        var care = await CareAsync();
        await ReadAsync(await PostRecordAsync(care.Caregiver, care.PatientId, NewUnplanned("Dipirona")));

        await ReadAsync(await EndAsync(care, NewEnd()));
        await ReadAsync(await StartShiftAsync(care.Next, care.PatientId, NewStart()));

        var received = await ToReceiveAsync(care.Next, care.PatientId);
        Assert.Contains("Dipirona: dado fora do plano, 500 mg", Text(received, "summary"));
    }

    private JsonObject NewUnplanned(string name)
    {
        var draft = NewRecord();
        draft["data"] = new JsonObject { ["type"] = "medication", ["name"] = name, ["dose"] = "500 mg" };
        return draft;
    }
}
