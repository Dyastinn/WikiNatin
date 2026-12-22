using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using WikiNatin.Data;

namespace WikiNatin.IntegrationTests.Spaces;

public class SpaceTableTests(PostgresFixture postgres) : IClassFixture<PostgresFixture>
{
    [Fact]
    public async Task Deleted_space_is_hidden()
    {
        await using var app = await postgres.StartAppAsync();
        await using var scope = app.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<WikiDbContext>();
        db.Spaces.Add(new Space { Name = "Network", Slug = "network" });
        db.Spaces.Add(new Space { Name = "Old", Slug = "old", DeletedAt = DateTimeOffset.UtcNow });
        await db.SaveChangesAsync();

        var names = await db.Spaces.Select(space => space.Name).ToListAsync();

        Assert.Equal(["Network"], names);
    }

    [Fact]
    public async Task Two_spaces_cannot_share_a_slug()
    {
        await using var app = await postgres.StartAppAsync();
        await using var scope = app.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<WikiDbContext>();
        db.Spaces.Add(new Space { Name = "Network", Slug = "network" });
        db.Spaces.Add(new Space { Name = "Network again", Slug = "network" });

        await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
    }
}
