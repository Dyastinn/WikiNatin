using System.Collections.Concurrent;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Testcontainers.PostgreSql;
using WikiNatin.Data;
using WikiNatin.Web.Infrastructure;

namespace WikiNatin.IntegrationTests;

// One Postgres container for the whole test run. Each test gets its own empty database, so the test classes
// can run at the same time (xunit.runner.json says how many). The tables are made once, and every test gets a copy,
// because running all migrations takes longer than most tests.
// Starting the app also takes longer than most tests, so a test with the usual settings gets an app that an earlier test
// is done with. Its database is new, its files are gone, and only one test uses it at a time.
public class PostgresFixture
{
    private const string TemplateName = "template_wiki";

    // Testcontainers removes it when the test run ends.
    private static readonly Lazy<Task<PostgreSqlContainer>> Container = new(StartContainerAsync);

    private static readonly Lazy<Task> Template = new(MakeTemplateAsync);

    // Started apps that no test uses now.
    private static readonly ConcurrentBag<TestApp> Idle = [];

    // The app with its own empty database, once all tables exist. Its clients are
    // signed in as an Admin, unless a test is about setup. With isNew, never one that an earlier test had, for a test about
    // how the app starts.
    public async Task<TestApp> StartAppAsync(
        bool isSetUp = true, string environment = "Development", string? publicAddress = null, string? scanner = null,
        int? mailPort = null, bool isNew = false, bool isBehindProxy = true, FakeCompany? company = null,
        bool hasWindowsLogin = false)
    {
        await Template.Value;

        // Setup is remembered by the app, so a test about that needs a new one.
        var isUsual = !isNew && isSetUp && environment == "Development" && publicAddress is null && scanner is null
            && mailPort is null && isBehindProxy && company is null && !hasWindowsLogin;
        if (isUsual && Idle.TryTake(out var app))
        {
            app.StartUsing();
            await ReplaceDatabaseAsync(app);
        }
        else
        {
            app = new TestApp(
                await CreateDatabaseAsync($"test_{Guid.NewGuid():N}", TemplateName), environment, publicAddress, scanner, mailPort,
                isUsual ? Idle : null, isBehindProxy, company, hasWindowsLogin);
            await WaitUntilReadyAsync(app);
        }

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

    // Under the same name, because the app keeps its settings.
    private static async Task ReplaceDatabaseAsync(TestApp app)
    {
        var name = new NpgsqlConnectionStringBuilder(app.Database).Database!;
        await using (var connection = new NpgsqlConnection((await Container.Value).GetConnectionString()))
        {
            await connection.OpenAsync();
            await using var command = new NpgsqlCommand($"DROP DATABASE {name} WITH (FORCE)", connection);
            await command.ExecuteNonQueryAsync();
        }

        await CreateDatabaseAsync(name, TemplateName);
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
