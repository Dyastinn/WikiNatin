using System.Net;

namespace WikiNatin.IntegrationTests;

[Collection(PostgresCollection.Name)]
public class DatabaseStatusTests(PostgresFixture postgres)
{
    [Fact]
    public async Task Database_is_reachable()
    {
        await using var app = await postgres.StartAppAsync();
        var client = app.CreateClient();

        var health = await client.GetAsync("/health");
        var home = await client.GetStringAsync("/");

        Assert.Equal(HttpStatusCode.OK, health.StatusCode);
        Assert.DoesNotContain("alert-error", home);
    }

    [Fact]
    public async Task Database_is_unreachable_but_the_home_page_still_loads()
    {
        await using var app = new TestApp();
        var client = app.CreateClient();

        var health = await client.GetAsync("/health");
        var home = await client.GetStringAsync("/");

        Assert.Equal(HttpStatusCode.ServiceUnavailable, health.StatusCode);
        Assert.Contains("alert-error", home);
    }
}
