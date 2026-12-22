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
}
