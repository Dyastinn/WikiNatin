using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Testcontainers.PostgreSql;
using WikiNatin.Data;

namespace WikiNatin.IntegrationTests;

// One Postgres container for the whole test run. Each test asks for its own empty database.
public class PostgresFixture : IAsyncLifetime
{
    // The same image as compose.yaml.
    private readonly PostgreSqlContainer container = new PostgreSqlBuilder("pgvector/pgvector:pg18").Build();

    public Task InitializeAsync() => container.StartAsync();

    public Task DisposeAsync() => container.DisposeAsync().AsTask();

    // The app with its own empty database, once all tables exist.
    public async Task<TestApp> StartAppAsync()
    {
        var app = new TestApp(await CreateDatabaseAsync());
        await using var scope = app.Services.CreateAsyncScope();
        var database = scope.ServiceProvider.GetRequiredService<WikiDbContext>().Database;

        using var limit = new CancellationTokenSource(TimeSpan.FromSeconds(30));
        while ((await database.GetPendingMigrationsAsync(limit.Token)).Any())
        {
            await Task.Delay(50, limit.Token);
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
