using System.Net;

namespace Zelar.Tests;

public class HealthTests(ApiFactory factory)
{
    [Fact]
    public async Task Health_responds_ok_with_the_database_up()
    {
        using var client = factory.CreateClient();

        var response = await client.GetAsync("/health", TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }
}
