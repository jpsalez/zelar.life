using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Authentication;
using Microsoft.EntityFrameworkCore;
using Zelar.Api.Common;
using Zelar.Api.Data;
using Zelar.Api.Modules.Auth;

namespace Zelar.Api.Modules.Inbox;

/// <summary>
/// O que muda nos pacientes da pessoa, na hora, sem o conteúdo: o app busca o que mostra. Termina quando o acesso vence
/// ou a equipe dela muda, e o app volta a conectar.
/// </summary>
public static class EventEndpoints
{
    /// <summary>Um sinal de vida, para o app e os proxies notarem a conexão caída.</summary>
    private static readonly TimeSpan KeepAlive = TimeSpan.FromSeconds(10);

    private record ChangeEvent(Guid PatientId, string Topic);

    public static void MapEvents(this IEndpointRouteBuilder api) =>
        // A emergência também chega a quem não confirmou o e-mail.
        api.MapGet("/events", StreamAsync).AllowUnconfirmedEmail();

    private static async Task StreamAsync(
        HttpContext http, ClaimsPrincipal principal, ZelarDbContext database, ChangeFeed feed, TimeProvider clock,
        IHostApplicationLifetime lifetime)
    {
        if (!feed.IsListening)
        {
            throw new ApiError(503, "events_unavailable", "As atualizações na hora estão fora do ar.");
        }

        var userId = principal.UserId();
        using var end = CancellationTokenSource.CreateLinkedTokenSource(
            http.RequestAborted, lifetime.ApplicationStopping);
        var access = await http.AuthenticateAsync();
        end.CancelAfter(access.Properties!.ExpiresUtc!.Value - clock.GetUtcNow());

        // Assina antes de ler a equipe, para uma saída no meio não passar em branco.
        HashSet<Guid> patients = [];
        var changes = feed.Subscribe(
            change => change.UserId is { } owner ? owner == userId : patients.Contains(change.PatientId), end.Token);
        patients = await database.Memberships
            .Where(member => member.UserId == userId && member.RemovedAt == null)
            .Select(member => member.PatientId)
            .ToHashSetAsync(end.Token);

        http.Response.ContentType = "text/event-stream";
        http.Response.Headers.CacheControl = "no-store";
        try
        {
            await SendAsync(http.Response, ":\n\n", end.Token);
            while (true)
            {
                var more = changes.WaitToReadAsync(end.Token).AsTask();
                while (await Task.WhenAny(more, Task.Delay(KeepAlive, end.Token)) != more)
                {
                    await SendAsync(http.Response, ":\n\n", end.Token);
                }

                if (!await more)
                {
                    return;
                }

                while (changes.TryRead(out var change))
                {
                    if (change.Topic == ChangeTopics.Members)
                    {
                        return;
                    }

                    var data = JsonSerializer.Serialize(
                        new ChangeEvent(change.PatientId, change.Topic), JsonSerializerOptions.Web);
                    await SendAsync(http.Response, $"data: {data}\n\n", end.Token);
                }
            }
        }
        catch (OperationCanceledException) when (end.IsCancellationRequested)
        {
            // A pessoa saiu, o acesso venceu ou o servidor está parando.
        }
        finally
        {
            await end.CancelAsync();
        }
    }

    private static async Task SendAsync(HttpResponse response, string text, CancellationToken cancellationToken)
    {
        await response.WriteAsync(text, cancellationToken);
        await response.Body.FlushAsync(cancellationToken);
    }
}
