using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using Zelar.Api.Modules.Records;

namespace Zelar.Tests;

public sealed partial class PatientTests
{
    private static Task<HttpResponseMessage> PutAccountsAsync(
        HttpClient client, JsonNode report, params Guid[] accountIds) => client.PutAsJsonAsync(
        ReportRoute(report, "/accounts"), new { accountIds, version = report["version"]!.GetValue<uint>() },
        Cancellation);

    private async Task<Guid> SeedAccountAsync(
        Guid patientId, Guid authorId, string what, int day, bool deleted = false)
    {
        var account = new Account
        {
            Id = Guid.CreateVersion7(),
            PatientId = patientId,
            AuthorUserId = authorId,
            What = what,
            Involved = "Joana",
            OccurredAt = Utc(day, 15),
            CreatedAt = _clock.Now,
            UpdatedAt = _clock.Now,
            DeletedAt = deleted ? _clock.Now : null,
        };
        await UsingDatabaseAsync(async database =>
        {
            database.Add(account);
            await database.SaveChangesAsync(Cancellation);
        });
        return account.Id;
    }

    [Fact]
    public async Task C9_3a_So_relato_marcado_e_igual_ao_original()
    {
        var (team, _) = await ReportTeamAsync();
        const string story = "  Ela gritou comigo,  sem motivo!\nFiquei chateada. ";
        var marked = await SeedAccountAsync(team.PatientId, team.CaregiverId, story, 3);
        await SeedAccountAsync(team.PatientId, team.CaregiverId, "Não marcado", 4);
        var outside = await SeedAccountAsync(team.PatientId, team.CaregiverId, "Fora do período", 8);
        var deleted = await SeedAccountAsync(team.PatientId, team.CaregiverId, "Apagado", 3, deleted: true);
        var report = await GenerateAsync(team.Owner, team.PatientId, "family");
        var selectable = (await GetAsync(team.Owner, ReportRoute(report, "/selectable-accounts"))).AsArray();

        var saved = await ReadAsync(await PutAccountsAsync(team.Owner, report, marked));

        Assert.Equal([story, "Não marcado"], selectable.Select(account => Text(account!, "text")));
        var quote = Assert.Single(Block(saved, "sensitive")["quotes"]!.AsArray())!;
        Assert.Equal((story, "Joana"), (Text(quote, "text"), Text(quote, "involved")));
        Assert.Equal(Local(3, 15), Instant(quote, "at"));
        Assert.Equal($"""["{marked}"]""", saved["noteIds"]!.ToJsonString());
        Assert.Contains(await AssertSourcedAsync(team.Owner, saved), source => Text(source!, "id") == $"{marked}");
        foreach (var refused in new[] { outside, deleted, Guid.NewGuid() })
        {
            await AssertErrorAsync(
                await PutAccountsAsync(team.Owner, saved, refused), HttpStatusCode.NotFound, "not_found");
        }

        var cleared = await ReadAsync(await PutAccountsAsync(team.Owner, saved));
        Assert.Empty(Block(cleared, "sensitive")["quotes"]!.AsArray());
        Assert.DoesNotContain(
            await AssertSourcedAsync(team.Owner, cleared), source => Text(source!, "id") == $"{marked}");
    }

    [Fact]
    public async Task C9_3a_Relato_invisivel_a_quem_gerou_e_recusado()
    {
        var (team, _) = await ReportTeamAsync();
        var others = await SeedAccountAsync(team.PatientId, team.CaregiverId, "Do cuidador", 3);
        var report = await GenerateAsync(team.Family, team.PatientId, "family");

        // Nem o responsável, que o vê, pode pô-lo no relatório do familiar.
        foreach (var client in new[] { team.Family, team.Owner })
        {
            Assert.Empty((await GetAsync(client, ReportRoute(report, "/selectable-accounts"))).AsArray());
            await AssertErrorAsync(
                await PutAccountsAsync(client, report, others), HttpStatusCode.NotFound, "not_found");
        }
    }

    private async Task<(Team Team, Guid AccountId, JsonNode Report)> MarkedReportAsync()
    {
        var (team, _) = await ReportTeamAsync();
        var accountId = await SeedAccountAsync(team.PatientId, team.CaregiverId, "Ela gritou.", 3);
        var report = await GenerateAsync(team.Owner, team.PatientId, "family");
        return (team, accountId, await ReadAsync(await PutAccountsAsync(team.Owner, report, accountId)));
    }

    private async Task AssertUnmarkedAsync(HttpClient client, JsonNode report, Guid accountId)
    {
        var reread = await GetAsync(client, ReportRoute(report));
        Assert.Empty(reread["noteIds"]!.AsArray());
        Assert.Empty(Block(reread, "sensitive")["quotes"]!.AsArray());
        var sources = await ReadAsync(await PostSourcesAsync(client, reread, [$"{accountId}"]));
        Assert.Empty(sources.AsArray());
    }

    [Fact]
    public async Task C9_3a_Relato_apagado_sai_do_relatorio_e_desfazer_nao_remarca()
    {
        var (team, accountId, report) = await MarkedReportAsync();

        var deleted = await RunToolAsync(team.Caregiver, team.PatientId, "delete_account", new { accountId });
        await AssertUnmarkedAsync(team.Owner, report, accountId);
        await ReadAsync(await UndoMessageAsync(team.Caregiver, team.PatientId, Id(deleted.Reply)));

        await AssertUnmarkedAsync(team.Owner, report, accountId);
    }

    [Fact]
    public async Task C9_3a_Relato_corrigido_sai_do_relatorio_e_volta_com_o_texto_novo()
    {
        var (team, accountId, report) = await MarkedReportAsync();

        var updated = await RunToolAsync(
            team.Caregiver, team.PatientId, "update_account",
            new { accountId, what = "Falou alto.", occurredAt = "", involved = "" });
        await AssertUnmarkedAsync(team.Owner, report, accountId);
        var current = await GetAsync(team.Owner, ReportRoute(report));
        var marked = await ReadAsync(await PutAccountsAsync(team.Owner, current, accountId));

        Assert.Equal("Falou alto.", Text(Block(marked, "sensitive")["quotes"]![0]!, "text"));
        await ReadAsync(await UndoMessageAsync(team.Caregiver, team.PatientId, Id(updated.Reply)));
        await AssertUnmarkedAsync(team.Owner, report, accountId);
    }

    [Fact]
    public async Task Relatorio_ja_conferido_mantem_o_relato_apagado()
    {
        var (team, accountId, report) = await MarkedReportAsync();
        await UsingDatabaseAsync(async database =>
        {
            var stored = await database.Reports.FindAsync([Id(report)], Cancellation);
            stored!.ReviewedAt = _clock.Now;
            await database.SaveChangesAsync(Cancellation);
        });

        await RunToolAsync(team.Caregiver, team.PatientId, "delete_account", new { accountId });

        var reread = await GetAsync(team.Owner, ReportRoute(report));
        Assert.Single(Block(reread, "sensitive")["quotes"]!.AsArray());
    }
}
