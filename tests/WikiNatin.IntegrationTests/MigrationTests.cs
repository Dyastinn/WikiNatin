using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using WikiNatin.Data;

namespace WikiNatin.IntegrationTests;

[Collection(PostgresCollection.Name)]
public class MigrationTests(PostgresFixture postgres)
{
    [Fact]
    public async Task App_creates_its_tables_in_an_empty_database()
    {
        await using var app = await postgres.StartAppAsync();
        await using var scope = app.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<WikiDbContext>();

        Assert.Empty(await db.Spaces.ToListAsync());
        Assert.False(db.Database.HasPendingModelChanges());
    }

    [Fact]
    public async Task New_content_remembers_when_it_was_created()
    {
        await using var app = await postgres.StartAppAsync();
        var before = DateTimeOffset.UtcNow.AddSeconds(-1);
        var space = await app.CreateSpaceAsync("Network");
        await app.CreatePageAsync(space, "Reset", await app.CreateSectionAsync(space, "Wi-Fi"));

        await using var scope = app.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<WikiDbContext>();
        var times = await db.Nodes.Select(node => node.CreatedAt).ToListAsync();
        times.Add((await db.Spaces.SingleAsync()).CreatedAt);

        Assert.Equal(3, times.Count);
        Assert.All(times, time => Assert.InRange(time!.Value, before, DateTimeOffset.UtcNow));
    }
}
