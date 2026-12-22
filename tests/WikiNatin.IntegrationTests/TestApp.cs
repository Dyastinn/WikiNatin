using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Npgsql;

namespace WikiNatin.IntegrationTests;

// The real app with its own database setting, so tests never touch a developer's database.
// Without a connection string, the database is unreachable.
public class TestApp(string? database = null, string environment = "Development") : WebApplicationFactory<Program>
{
    private const string Unreachable = "Host=127.0.0.1;Port=1;Database=none;Username=none;Password=none";

    public string? Database => database;

    // Every app would watch its files for changes. Linux allows only 128 watchers for all programs of a user,
    // so many apps in one test run can reach that. Checking the files now and then has no such limit.
    static TestApp() => Environment.SetEnvironmentVariable("DOTNET_USE_POLLING_FILE_WATCHER", "true");

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment(environment);
        builder.UseSetting("ConnectionStrings:Database", database ?? Unreachable);
    }

    // Every test has its own database. Connections kept open for it would add up to the limit of Postgres.
    public override async ValueTask DisposeAsync()
    {
        await base.DisposeAsync();
        await using var connection = new NpgsqlConnection(database ?? Unreachable);
        NpgsqlConnection.ClearPool(connection);
        GC.SuppressFinalize(this);
    }
}
