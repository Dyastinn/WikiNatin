using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Testcontainers.PostgreSql;
using WikiNatin.Data;
using WikiNatin.Web.Infrastructure;

namespace WikiNatin.IntegrationTests;

// One Postgres container for the whole test run. Each test asks for its own empty database, so the test classes
// can run at the same time (xunit.runner.json says how many). The tables are made once, and every test gets a copy,
// because running all migrations takes longer than most tests.
public class PostgresFixture
{
    private const string TemplateName = "template_wiki";

    // Testcontainers removes it when the test run ends.
    private static readonly Lazy<Task<PostgreSqlContainer>> Container = new(StartContainerAsync);

    private static readonly Lazy<Task> Template = new(MakeTemplateAsync);

    // The app with its own empty database, once all tables exist. Its clients are
    // signed in as an Admin, unless a test is about setup.
    public async Task<TestApp> StartAppAsync(
        bool isSetUp = true, string environment = "Development", string? publicAddress = null, string? scanner = null)
    {
        await Template.Value;
        var app = new TestApp(await CreateDatabaseAsync($"test_{Guid.NewGuid():N}", TemplateName), environment, publicAddress, scanner);
        await WaitUntilReadyAsync(app);
        await using var scope = app.Services.CreateAsyncScope();
        if (isSetUp)
        {
            app.SignInCookie = await app.CreateUserAsync("Test user", isAdmin: true);
            app.AdminId = await scope.ServiceProvider.GetRequiredService<WikiDbContext>().Users.Select(user => user.Id).SingleAsync();
        }

        return app;
    }

    // The app makes the tables itself when it starts, as on a new install.
    private static async Task MakeTemplateAsync()
    {
        // Without a pool, no connection stays open, because Postgres only copies a database that nobody uses.
        var address = await CreateDatabaseAsync(TemplateName, "template1");
        await using var app = new TestApp(new NpgsqlConnectionStringBuilder(address) { Pooling = false }.ConnectionString);
        await WaitUntilReadyAsync(app);
    }

    private static async Task WaitUntilReadyAsync(TestApp app)
    {
        await using var scope = app.Services.CreateAsyncScope();
        var database = scope.ServiceProvider.GetRequiredService<DatabaseStatus>();
        using var limit = new CancellationTokenSource(TimeSpan.FromSeconds(30));
        while (!await database.IsReadyAsync(limit.Token))
        {
            await Task.Delay(50, limit.Token);
        }
    }

    private static async Task<string> CreateDatabaseAsync(string name, string template)
    {
        var container = await Container.Value;
        await using var connection = new NpgsqlConnection(container.GetConnectionString());
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand($"CREATE DATABASE {name} TEMPLATE {template}", connection);
        await command.ExecuteNonQueryAsync();

        return new NpgsqlConnectionStringBuilder(container.GetConnectionString()) { Database = name }.ConnectionString;
    }

    // The same image as compose.yaml. It doesn't wait for the disk, because nothing has to survive the tests.
    private static async Task<PostgreSqlContainer> StartContainerAsync()
    {
        var container = new PostgreSqlBuilder("postgres:18-trixie")
            .WithCommand("-c", "max_connections=300", "-c", "fsync=off", "-c", "full_page_writes=off", "-c", "synchronous_commit=off")
            .Build();
        await container.StartAsync();
        return container;
    }
}
