using System.Net;
using Microsoft.Extensions.DependencyInjection;
using WikiNatin.Data;
using WikiNatin.Web.Infrastructure;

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
    public async Task Database_without_its_tables_is_not_ready()
    {
        await using var app = await postgres.StartAppAsync();
        await using var scope = app.Services.CreateAsyncScope();
        var status = new DatabaseStatus(
            scope.ServiceProvider.GetRequiredService<WikiDbContext>(), new MigrationState());

        Assert.False(await status.IsReadyAsync(CancellationToken.None));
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
