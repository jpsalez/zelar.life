using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Zelar.Api.Common;
using Zelar.Api.Data;

namespace Zelar.Tests;

public class PersistenceTests(ApiFactory factory)
{
    private static readonly DateTimeOffset Now = new(2030, 1, 2, 3, 4, 5, TimeSpan.Zero);

    [Fact]
    public async Task Stale_version_responds_conflict_and_saves_neither_change_nor_audit()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var api = factory.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
        {
            services.AddScoped<TestDbContext>();
            services.AddSingleton<TimeProvider>(new FakeClock(Now));
            services.AddSingleton<IStartupFilter, NoteEndpoint>();
        }));
        await using var scope = api.Services.CreateAsyncScope();
        var database = scope.ServiceProvider.GetRequiredService<TestDbContext>();
        await database.Database.ExecuteSqlRawAsync(
            """CREATE TABLE "Notes" ("Id" uuid PRIMARY KEY, "Text" text NOT NULL)""", cancellationToken);
        var note = new Note { Text = "original" };
        database.Add(note);
        await database.SaveChangesAsync(cancellationToken);
        using var client = api.CreateClient();
        var path = $"/notes/{note.Id}?version={note.Version}";

        var first = await client.PostAsync($"{path}&text=first", null, cancellationToken);
        var second = await client.PostAsync($"{path}&text=second", null, cancellationToken);

        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, second.StatusCode);
        var problem = await second.Content.ReadFromJsonAsync<JsonElement>(cancellationToken);
        Assert.Equal("conflict", problem.GetProperty("code").GetString());
        database.ChangeTracker.Clear();
        Assert.Equal("first", (await database.Notes.SingleAsync(cancellationToken)).Text);
        var audit = await database.AuditEntries.SingleAsync(entry => entry.EntityId == note.Id, cancellationToken);
        Assert.Equal(Now, audit.At);
        Assert.Equal("""{"text": "first"}""", audit.After);
    }

    private class NoteEndpoint : IStartupFilter
    {
        public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next) => app =>
        {
            next(app);
            app.UseRouting();
            app.UseEndpoints(endpoints => endpoints.MapPost("/notes/{id}", async (
                Guid id, uint version, string text, TestDbContext database, TimeProvider clock,
                CancellationToken cancellationToken) =>
            {
                var note = await database.Notes.SingleAsync(note => note.Id == id, cancellationToken);
                database.Entry(note).Property(note => note.Version).OriginalValue = version;
                note.Text = text;
                database.Add(new AuditEntry
                {
                    PatientId = Guid.CreateVersion7(),
                    Via = AuditVia.System,
                    Action = "update",
                    EntityType = nameof(Note),
                    EntityId = id,
                    After = JsonSerializer.Serialize(new { text }),
                    At = clock.GetUtcNow(),
                });
                await database.SaveChangesAsync(cancellationToken);
            }));
        };
    }
}
