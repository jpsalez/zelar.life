using System.Net;
using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using Zelar.Api.Modules.Inbox;
using Zelar.Api.Modules.Records;
using Zelar.Api.Modules.Team;

namespace Zelar.Tests;

/// <summary>Relatos: gravados pelo assistente, vistos só pelo autor e pelo responsável.</summary>
public sealed partial class PatientTests
{
    private const string Story = "A Joana gritou com ela no almoço.";

    [Fact]
    public async Task C9_3a_Relato_com_as_palavras_so_para_autor_e_responsavel()
    {
        var team = await TeamAsync();

        var run = await SaveAccountAsync(team.Family, team.PatientId);

        var card = Assert.Single(run.Reply["saved"]!.AsArray())!;
        Assert.Equal("note", Text(card, "kind"));
        Assert.Contains(Story, Text(card, "detail"));
        Assert.Contains("Só você e quem organiza o cuidado veem", Text(card, "detail"));
        foreach (var client in new[] { team.Family, team.Owner })
        {
            var account = Assert.Single(await AccountsAsync(client, team.PatientId));
            Assert.Equal((Story, "Joana"), (Text(account, "text"), Text(account, "involved")));
        }

        Assert.Empty(await AccountsAsync(team.Caregiver, team.PatientId));
        var export = await GetAsync(team.Owner, Route(team.PatientId, "export"));
        Assert.Equal(Story, Text(Assert.Single(export["accounts"]!.AsArray())!, "text"));
        foreach (var hidden in new[] { "audit", "assistantActions", "notices", "conversation" })
        {
            Assert.DoesNotContain("gritou", export[hidden]!.ToJsonString());
        }

        var actions = await ActionsAsync(team.Owner, team.PatientId);
        Assert.DoesNotContain("gritou", Assert.Single(actions).ToJsonString());
    }

    [Fact]
    public async Task C6_Novo_relato_sem_texto()
    {
        var team = await TeamAsync();

        await SaveAccountAsync(team.Caregiver, team.PatientId);

        var item = Assert.Single(await InboxAsync(team.Owner));
        Assert.Equal(("private_note", "Novo relato"), (Text(item, "kind"), Text(item, "title")));
        Assert.DoesNotContain("gritou", item.ToJsonString());
        Assert.DoesNotContain("Joana", item.ToJsonString());
        Assert.Equal("Novo relato: Dona Maria", PushText.Of(InboxKind.PrivateNote, pending: false, "Dona Maria"));
        Assert.Empty(await InboxAsync(team.Family));
        Assert.Empty(await InboxAsync(team.Caregiver));
    }

    [Fact]
    public async Task C3_11_Autor_corrige_e_apaga_o_relato_e_pode_desfazer()
    {
        var team = await TeamAsync();
        await SaveAccountAsync(team.Caregiver, team.PatientId);
        var id = Id(Assert.Single(await AccountsAsync(team.Caregiver, team.PatientId)));

        var updated = await RunToolAsync(
            team.Caregiver, team.PatientId, "update_account",
            new { accountId = id, what = "Falou alto.", occurredAt = "", involved = "" });
        Assert.Equal("Falou alto.", await StoryAsync(team.Owner, team.PatientId));
        await ReadAsync(await UndoMessageAsync(team.Caregiver, team.PatientId, Id(updated.Reply)));
        Assert.Equal(Story, await StoryAsync(team.Owner, team.PatientId));

        var deleted = await RunToolAsync(team.Caregiver, team.PatientId, "delete_account", new { accountId = id });
        Assert.DoesNotContain("gritou", deleted.Reply["saved"]!.ToJsonString());
        Assert.Empty(await AccountsAsync(team.Owner, team.PatientId));
        Assert.Empty(await InboxAsync(team.Owner));
        await ReadAsync(await UndoMessageAsync(team.Caregiver, team.PatientId, Id(deleted.Reply)));
        Assert.Equal(Story, await StoryAsync(team.Owner, team.PatientId));
        Assert.Single(await InboxAsync(team.Owner));
    }

    [Fact]
    public async Task Desfazer_o_relato_no_prazo_o_apaga_e_fora_dele_nao()
    {
        var team = await TeamAsync();
        var run = await SaveAccountAsync(team.Caregiver, team.PatientId);
        var other = await SaveAccountAsync(team.Family, team.PatientId);

        await ReadAsync(await UndoMessageAsync(team.Caregiver, team.PatientId, Id(run.Reply)));
        await LaterAsync(TimeSpan.FromHours(25), team.Family);

        await AssertErrorAsync(
            await UndoMessageAsync(team.Family, team.PatientId, Id(other.Reply)),
            HttpStatusCode.Conflict, "undo_expired");
        await UsingDatabaseAsync(async database =>
            Assert.Equal(1, await database.Accounts.CountAsync(a => a.DeletedAt == null, Cancellation)));
    }

    [Fact]
    public async Task Relato_desfeito_nao_volta_pelo_desfazer_do_apagamento()
    {
        var team = await TeamAsync();
        var saved = await SaveAccountAsync(team.Caregiver, team.PatientId);
        var id = Id(Assert.Single(await AccountsAsync(team.Caregiver, team.PatientId)));
        var deleted = await RunToolAsync(team.Caregiver, team.PatientId, "delete_account", new { accountId = id });
        await ReadAsync(await UndoMessageAsync(team.Caregiver, team.PatientId, Id(saved.Reply)));

        await AssertErrorAsync(
            await UndoMessageAsync(team.Caregiver, team.PatientId, Id(deleted.Reply)),
            HttpStatusCode.Conflict, "conflict");

        Assert.Empty(await AccountsAsync(team.Owner, team.PatientId));
        Assert.Empty(await InboxAsync(team.Owner));
    }

    [Fact]
    public async Task C9_3a_Passado_o_prazo_o_texto_apagado_e_o_anterior_nao_sobram()
    {
        var team = await TeamAsync();
        await SaveAccountAsync(team.Caregiver, team.PatientId);
        await SaveAccountAsync(team.Family, team.PatientId);
        var accounts = await AccountsAsync(team.Caregiver, team.PatientId);
        var kept = await AccountsAsync(team.Family, team.PatientId);
        await RunToolAsync(
            team.Family, team.PatientId, "update_account",
            new { accountId = Id(kept[0]), what = "Falou alto.", occurredAt = "", involved = "" });
        await RunToolAsync(
            team.Caregiver, team.PatientId, "delete_account", new { accountId = Id(accounts[0]) });

        await RunJobsAsync();
        Assert.Equal([Story, "Falou alto."], await StoredTextsAsync());
        _clock.Now += TimeSpan.FromHours(25);
        await RunJobsAsync();

        Assert.Equal(["", "Falou alto."], await StoredTextsAsync());
        await UsingDatabaseAsync(async database => Assert.All(
            await database.Accounts.ToListAsync(Cancellation), account =>
            {
                Assert.Null(account.Previous);
                Assert.Equal(account.DeletedAt is null ? "Joana" : null, account.Involved);
            }));
    }

    private async Task<string[]> StoredTextsAsync()
    {
        string[] texts = [];
        await UsingDatabaseAsync(async database => texts =
            [.. (await database.Accounts.Select(account => account.What).ToListAsync(Cancellation))
                .Order(StringComparer.Ordinal)]);
        return texts;
    }

    [Fact]
    public async Task C3_11_So_o_autor_muda_o_relato_e_so_ate_24_horas()
    {
        var team = await TeamAsync();
        await SaveAccountAsync(team.Caregiver, team.PatientId);
        var input = new { accountId = Id(Assert.Single(await AccountsAsync(team.Owner, team.PatientId))) };

        var byOwner = await RunToolAsync(team.Owner, team.PatientId, "delete_account", input);
        await LaterAsync(TimeSpan.FromHours(25), team.Caregiver);
        var late = await RunToolAsync(team.Caregiver, team.PatientId, "delete_account", input);

        Assert.Equal((true, "Não encontrado."), (byOwner.IsError, byOwner.Result));
        Assert.True(late.IsError);
        Assert.Contains("24 horas", late.Result);
        await UsingDatabaseAsync(async database =>
            Assert.Null((await database.Accounts.SingleAsync(Cancellation)).DeletedAt));
    }

    [Fact]
    public async Task Consulta_de_relatos_pelo_assistente_so_traz_os_de_quem_fala()
    {
        var team = await TeamAsync();
        await SaveAccountAsync(team.Caregiver, team.PatientId);
        var period = new { from = "2030-01-01", to = "2030-01-01" };

        var own = await RunToolAsync(team.Caregiver, team.PatientId, "get_my_accounts", period);
        var owner = await RunToolAsync(team.Owner, team.PatientId, "get_my_accounts", period);

        Assert.Equal(Story, Text(Assert.Single(own.Json["accounts"]!.AsArray())!, "text"));
        Assert.Empty(owner.Json["accounts"]!.AsArray());
    }

    [Fact]
    public async Task C1_7_Ex_membro_nao_le_relatos()
    {
        var team = await TeamAsync();
        var (removed, removedId) = await SignUpAsync();
        await AddMemberAsync(removedId, team.PatientId, Role.Caregiver, removedAt: _clock.Now);

        await AssertErrorAsync(
            await removed.GetAsync(Route(team.PatientId, "accounts"), Cancellation),
            HttpStatusCode.NotFound, "not_found");
    }

    private Task<ToolRun> SaveAccountAsync(HttpClient client, Guid patientId) =>
        RunToolAsync(
            client, patientId, "save_account", new { what = Story, occurredAt = "", involved = "Joana" });

    private static async Task<JsonNode[]> AccountsAsync(HttpClient client, Guid patientId) =>
        [.. (await GetAsync(client, Route(patientId, "accounts"))).AsArray().Select(account => account!)];

    private static async Task<string> StoryAsync(HttpClient client, Guid patientId) =>
        Text(Assert.Single(await AccountsAsync(client, patientId)), "text");
}
