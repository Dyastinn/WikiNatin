using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Testcontainers.PostgreSql;
using WikiNatin.Data;
using WikiNatin.Web.Infrastructure;

namespace WikiNatin.IntegrationTests;

// One Postgres container for the whole test run. Each test asks for its own empty database.
public class PostgresFixture : IAsyncLifetime
{
    // The same image as compose.yaml.
    private readonly PostgreSqlContainer container = new PostgreSqlBuilder("pgvector/pgvector:pg18").Build();

    public Task InitializeAsync() => container.StartAsync();

    public Task DisposeAsync() => container.DisposeAsync().AsTask();

    // The app with its own empty database, once all tables exist. It has one user, because without one every
    // page leads to setup. That user has no password, because hashing one for every test takes long.
    public async Task<TestApp> StartAppAsync(bool isSetUp = true)
    {
        var app = new TestApp(await CreateDatabaseAsync());
        await using var scope = app.Services.CreateAsyncScope();
        var database = scope.ServiceProvider.GetRequiredService<DatabaseStatus>();

        using var limit = new CancellationTokenSource(TimeSpan.FromSeconds(30));
        while (!await database.IsReadyAsync(limit.Token))
        {
            await Task.Delay(50, limit.Token);
        }

        if (isSetUp)
        {
            var db = scope.ServiceProvider.GetRequiredService<WikiDbContext>();
            db.Users.Add(new User { Name = "Test user" });
            await db.SaveChangesAsync(limit.Token);
        }

        return app;
    }

    private async Task<string> CreateDatabaseAsync()
    {
        var name = $"test_{Guid.NewGuid():N}";
        await using var connection = new NpgsqlConnection(container.GetConnectionString());
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand($"CREATE DATABASE {name}", connection);
        await command.ExecuteNonQueryAsync();

        return new NpgsqlConnectionStringBuilder(container.GetConnectionString()) { Database = name }.ConnectionString;
    }
}

[CollectionDefinition(Name)]
public class PostgresCollection : ICollectionFixture<PostgresFixture>
{
    public const string Name = "Postgres";
}
