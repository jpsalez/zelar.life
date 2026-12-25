using System.Net;
using System.Text.Json.Nodes;

namespace Zelar.Tests;

/// <summary>O mesmo id de registro enviado de novo: só o mesmo conteúdo é reenvio.</summary>
public sealed partial class PatientTests
{
    [Theory]
    [InlineData("note", "\"Completei a descrição\"")]
    [InlineData("data", """{"type": "mood", "mood": "agitated"}""")]
    [InlineData("at", "\"2030-01-02T01:00:00+00:00\"")]
    public async Task Reenvio_com_conteudo_diferente_responde_conflito_com_o_gravado(string field, string value)
    {
        var (owner, _) = await SignUpAsync();
        var patientId = await CreatePatientAsync(owner);
        var draft = NewRecord();
        var saved = await ReadAsync(await PostRecordAsync(owner, patientId, draft));
        draft[field] = JsonNode.Parse(value);

        var response = await PostRecordAsync(owner, patientId, draft);

        var problem = await AssertErrorAsync(response, HttpStatusCode.Conflict, "conflict");
        Assert.True(JsonNode.DeepEquals(saved, JsonNode.Parse(problem.GetProperty("current").GetRawText())));
        var kept = await GetAsync(owner, Route(patientId, $"records/{Id(saved)}"));
        Assert.True(JsonNode.DeepEquals(saved, kept), kept.ToJsonString());
    }

    [Fact]
    public async Task Reenvio_com_outra_situacao_ou_outra_tarefa_responde_conflito()
    {
        var (owner, _) = await SignUpAsync();
        var patientId = await CreatePatientAsync(owner);
        var dose = NewDose(await MedicationTaskAsync(owner, patientId));
        await ReadAsync(await PostRecordAsync(owner, patientId, dose));
        var notDone = dose.DeepClone().AsObject();
        notDone["status"] = "notDone";
        notDone["reason"] = "Recusou";
        var otherTask = dose.DeepClone().AsObject();
        otherTask["taskId"] = Text(dose, "taskId").Replace("20:00", "08:00");

        foreach (var changed in new[] { notDone, otherTask })
        {
            await AssertErrorAsync(
                await PostRecordAsync(owner, patientId, changed), HttpStatusCode.Conflict, "conflict");
        }
    }

    [Fact]
    public async Task Reenvio_igual_devolve_o_existente_mesmo_com_outra_hora_de_lancamento()
    {
        var (owner, _) = await SignUpAsync();
        var patientId = await CreatePatientAsync(owner);
        var draft = NewRecord();
        var saved = await ReadAsync(await PostRecordAsync(owner, patientId, draft));
        draft["createdAt"] = _clock.Now.AddMinutes(1);

        var response = await PostRecordAsync(owner, patientId, draft);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.True(JsonNode.DeepEquals(saved, await ReadAsync(response)));
    }

    [Fact]
    public async Task Reenvio_igual_com_instante_mais_fino_que_o_microssegundo_devolve_o_existente()
    {
        var (owner, _) = await SignUpAsync();
        var patientId = await CreatePatientAsync(owner);
        var draft = NewRecord(at: _clock.Now.AddMinutes(-1).AddTicks(1234567));
        await ReadAsync(await PostRecordAsync(owner, patientId, draft));

        var response = await PostRecordAsync(owner, patientId, draft);

        Assert.EndsWith(".1234567+00:00", draft["at"]!.ToJsonString().Trim('"'));
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task Reenvio_de_registro_desfeito_responde_conflito()
    {
        var (owner, _) = await SignUpAsync();
        var patientId = await CreatePatientAsync(owner);
        var draft = NewRecord();
        var saved = await ReadAsync(await PostRecordAsync(owner, patientId, draft));
        await UndoRecordAsync(owner, patientId, saved, _clock.Now);

        var response = await PostRecordAsync(owner, patientId, draft);

        var problem = await AssertErrorAsync(response, HttpStatusCode.Conflict, "conflict");
        Assert.True(problem.GetProperty("current").TryGetProperty("deletedAt", out _));
    }

    [Fact]
    public async Task C10_1_Fila_reenviada_com_o_lancamento_corrigido_e_desfeito_e_duplicada()
    {
        var (owner, _) = await SignUpAsync();
        var patientId = await CreatePatientAsync(owner);
        var draft = NewRecord();
        var created = Assert.Single(await SendAsync(owner, Item(patientId, draft)));
        Assert.Equal("accepted", Text(created, "outcome"));
        var change = NewChange(await GetAsync(owner, Route(patientId, $"records/{Id(draft)}")));
        change["id"] = Id(draft);
        JsonObject[] items =
        [
            Item(patientId, draft), Item(patientId, change, "update"),
            Item(patientId, UndoPayload(draft), "delete"),
        ];
        await SendAsync(owner, items);

        var resent = await SendAsync(owner, items);

        Assert.Equal(["duplicate", "duplicate", "duplicate"], resent.Select(result => Text(result, "outcome")));
    }

    [Fact]
    public async Task Fila_com_o_mesmo_id_e_outro_conteudo_e_recusada()
    {
        var (owner, _) = await SignUpAsync();
        var patientId = await CreatePatientAsync(owner);
        var draft = NewRecord();
        await SendAsync(owner, Item(patientId, draft));
        draft["note"] = "Completei a descrição";

        var result = Assert.Single(await SendAsync(owner, Item(patientId, draft)));

        Assert.Equal("rejected", Text(result, "outcome"));
        Assert.Equal("conflict", Text(result, "code"));
        // Como na rota direta, a recusa traz o que está gravado.
        Assert.Equal(Id(draft), Id(result["current"]!));
        Assert.Null(result["current"]!["note"]);
    }
}
