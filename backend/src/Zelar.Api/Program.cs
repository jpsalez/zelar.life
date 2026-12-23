using Microsoft.EntityFrameworkCore;
using Zelar.Api.Data;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddDbContext<ZelarDbContext>(options =>
    options.UseNpgsql(builder.Configuration.GetConnectionString("Zelar")));

var app = builder.Build();

app.MapGet("/health", async (ZelarDbContext database, CancellationToken cancellationToken) =>
    await database.Database.CanConnectAsync(cancellationToken)
        ? Results.Ok()
        : Results.StatusCode(StatusCodes.Status503ServiceUnavailable));

app.Run();
