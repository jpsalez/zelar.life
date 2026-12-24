using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Zelar.Api.Common;

namespace Zelar.Tests;

public sealed class ApiErrorTests(FailingApi failing) : IClassFixture<FailingApi>
{
    private readonly WebApplicationFactory<Program> _api = failing.Api;

    [Theory]
    [InlineData("/missing", HttpStatusCode.NotFound, "not_found")]
    [InlineData("/unauthenticated", HttpStatusCode.Unauthorized, "unauthenticated")]
    [InlineData("/forbidden", HttpStatusCode.Forbidden, "forbidden")]
    [InlineData("/number?value=abc", HttpStatusCode.BadRequest, "validation")]
    [InlineData("/rule", HttpStatusCode.Conflict, "shift_already_active")]
    [InlineData("/crash", HttpStatusCode.InternalServerError, "internal_error")]
    [InlineData("/too-large", HttpStatusCode.RequestEntityTooLarge, "payload_too_large")]
    [InlineData("/photos/too-large", HttpStatusCode.RequestEntityTooLarge, "photo_too_large")]
    [InlineData("/prescription-readings", HttpStatusCode.RequestEntityTooLarge, "photo_too_large")]
    public async Task Errors_are_problem_json_with_a_stable_code(string path, HttpStatusCode status, string code)
    {
        using var client = _api.CreateClient();

        var response = await client.GetAsync(path, TestContext.Current.CancellationToken);
        var body = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);

        Assert.Equal(status, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        Assert.Equal(code, JsonDocument.Parse(body).RootElement.GetProperty("code").GetString());
        Assert.DoesNotContain("segredo", body);
    }

    [Fact]
    public async Task Validation_errors_are_listed_by_field()
    {
        using var client = _api.CreateClient();

        var response = await client.GetAsync("/invalid", TestContext.Current.CancellationToken);
        var invalid = await response.Content.ReadFromJsonAsync<JsonElement>(TestContext.Current.CancellationToken);

        Assert.Equal("validation", invalid.GetProperty("code").GetString());
        Assert.Equal("Informe o nome.", invalid.GetProperty("errors").GetProperty("name")[0].GetString());
    }
}

/// <summary>Uma API só para a classe: as rotas que falham não têm estado.</summary>
public sealed class FailingApi(ApiFactory factory) : IDisposable
{
    public WebApplicationFactory<Program> Api { get; } = factory.CreateIsolated(builder =>
        builder.ConfigureTestServices(services => services.AddSingleton<IStartupFilter, FailingEndpoints>()));

    public void Dispose() => Api.Dispose();

    private class FailingEndpoints : IStartupFilter
    {
        public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next) => app =>
        {
            next(app);
            app.UseRouting();
            app.UseEndpoints(Map);
        };

        private static void Map(IEndpointRouteBuilder endpoints)
        {
            endpoints.MapGet("/unauthenticated", () => Results.Unauthorized());
            endpoints.MapGet("/forbidden", () => Results.StatusCode(StatusCodes.Status403Forbidden));
            endpoints.MapGet("/number", (int value) => value);
            foreach (var path in new[] { "/too-large", "/photos/too-large", "/prescription-readings" })
            {
                endpoints.MapGet(path, () => Results.StatusCode(StatusCodes.Status413PayloadTooLarge));
            }

            endpoints.MapGet("/invalid", () => Results.ValidationProblem(
                new Dictionary<string, string[]> { ["name"] = ["Informe o nome."] }));
            endpoints.MapGet("/rule", IResult () =>
                throw new ApiError(409, "shift_already_active", "Já existe um turno em andamento."));
            endpoints.MapGet("/crash", IResult () => throw new InvalidOperationException("segredo"));
        }
    }
}
