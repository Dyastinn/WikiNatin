using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Testcontainers.PostgreSql;
using WikiNatin.Data;
using WikiNatin.Web.Infrastructure;

namespace WikiNatin.IntegrationTests;

// One Postgres container for the whole test run. Each test asks for its own empty database, so the test classes
// can run at the same time (xunit.runner.json says how many).
public class PostgresFixture
{
    // Testcontainers removes it when the test run ends.
    private static readonly Lazy<Task<PostgreSqlContainer>> Container = new(StartContainerAsync);

    // The app with its own empty database, once all tables exist. Its clients are
    // signed in as an Admin, unless a test is about setup.
    public async Task<TestApp> StartAppAsync(
        bool isSetUp = true, string environment = "Development", string? publicAddress = null, string? scanner = null)
    {
        var app = new TestApp(await CreateDatabaseAsync(), environment, publicAddress, scanner);
        await using var scope = app.Services.CreateAsyncScope();
        var database = scope.ServiceProvider.GetRequiredService<DatabaseStatus>();

        using var limit = new CancellationTokenSource(TimeSpan.FromSeconds(30));
        while (!await database.IsReadyAsync(limit.Token))
        {
            await Task.Delay(50, limit.Token);
        }

        if (isSetUp)
        {
            app.SignInCookie = await app.CreateUserAsync("Test user", isAdmin: true);
            app.AdminId = await scope.ServiceProvider.GetRequiredService<WikiDbContext>().Users.Select(user => user.Id).SingleAsync();
        }

        return app;
    }

    private async Task<string> CreateDatabaseAsync()
    {
        var container = await Container.Value;
        var name = $"test_{Guid.NewGuid():N}";
        await using var connection = new NpgsqlConnection(container.GetConnectionString());
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand($"CREATE DATABASE {name}", connection);
        await command.ExecuteNonQueryAsync();

        return new NpgsqlConnectionStringBuilder(container.GetConnectionString()) { Database = name }.ConnectionString;
    }

    // The same image as compose.yaml.
    private static async Task<PostgreSqlContainer> StartContainerAsync()
    {
        var container = new PostgreSqlBuilder("pgvector/pgvector:pg18")
            .WithCommand("-c", "max_connections=300")
            .Build();
        await container.StartAsync();
        return container;
    }
}
