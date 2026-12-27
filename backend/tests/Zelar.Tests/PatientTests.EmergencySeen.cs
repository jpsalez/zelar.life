using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;

namespace Zelar.Tests;

public sealed partial class PatientTests
{
    [Fact]
    public async Task Quem_foi_avisado_aparece_como_visto_ao_receber_ou_responder()
    {
        var team = await TeamAsync();
        var triggered = await ReadAsync(await TriggerAsync(team.Caregiver, team.PatientId, NewEmergency()));
        Assert.Equal(2, triggered["notified"]!.AsArray().Count);
        Assert.Empty(Seen(triggered));

        _clock.Now = _clock.Now.AddMinutes(1);
        var first = _clock.Now;
        // Quem disparou não foi avisado: consultar não marca ninguém.
        Assert.Empty(Seen(await ReadAsync(await GetActiveAsync(team.Caregiver, team.PatientId))));
        Assert.Equal([first], Seen(await ReadAsync(await GetActiveAsync(team.Family, team.PatientId))));
        _clock.Now = first.AddMinutes(1);
        Assert.Equal([first], Seen(await ReadAsync(await GetActiveAsync(team.Family, team.PatientId))));

        var answered = await ReadAsync(await RespondAsync(team.Owner, team.PatientId, Id(triggered), "coming"));

        Assert.Equal([first, _clock.Now], Seen(answered).Order());
    }

    [Fact]
    public async Task Alarme_que_toca_de_novo_ainda_nao_foi_visto()
    {
        var team = await TeamAsync();
        await ReadAsync(await TriggerAsync(team.Caregiver, team.PatientId, NewEmergency()));
        await ReadAsync(await GetActiveAsync(team.Owner, team.PatientId));
        _clock.Now = _clock.Now.AddMinutes(1);

        var again = await ReadAsync(await TriggerAsync(team.Caregiver, team.PatientId, NewEmergency()));

        Assert.Equal(2, again["notified"]!.AsArray().Count);
        Assert.Empty(Seen(again));
    }

    private static DateTimeOffset[] Seen(JsonNode emergency) =>
    [
        .. emergency["notified"]!.AsArray()
            .Where(person => person!["seenAt"] is not null)
            .Select(person => person!["seenAt"]!.GetValue<DateTimeOffset>()),
    ];
}
