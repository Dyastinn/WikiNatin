using System.Collections.Concurrent;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Logging;
using Npgsql;
using WikiNatin.Data;

namespace WikiNatin.IntegrationTests;

// The real app with its own database setting, so tests never touch a developer's database.
// Without a connection string, the database is unreachable.
public class TestApp(string? database = null, string environment = "Development", string? publicAddress = null, string? scanner = null)
    : WebApplicationFactory<Program>
{
    private const string Unreachable = "Host=127.0.0.1;Port=1;Database=none;Username=none;Password=none";

    public string? Database => database;

    // What the app logged as an error, or worse.
    public ConcurrentQueue<string> Errors { get; } = new();

    // Uploads of this app. Removed when the test ends.
    public string FilesFolder { get; } = Path.Combine(Path.GetTempPath(), $"wikinatin-test-{Guid.NewGuid():N}");

    // Sent by every client, so tests are signed in as this user. Null when nobody is.
    public string? SignInCookie { get; set; }

    // The user of that cookie. An Admin.
    public long AdminId { get; set; }

    public HttpClient CreateSignedOutClient(bool followsRedirects = true)
    {
        var client = CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = followsRedirects });
        client.DefaultRequestHeaders.Remove("Cookie");
        return client;
    }

    protected override void ConfigureClient(HttpClient client)
    {
        base.ConfigureClient(client);
        if (SignInCookie is not null)
        {
            client.DefaultRequestHeaders.Add("Cookie", SignInCookie);
        }
    }

    // Every app would watch its files for changes. Linux allows only 128 watchers for all programs of a user,
    // so many apps in one test run can reach that. Checking the files now and then has no such limit.
    static TestApp() => Environment.SetEnvironmentVariable("DOTNET_USE_POLLING_FILE_WATCHER", "true");

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment(environment);
        builder.ConfigureLogging(logging => logging.AddProvider(new ErrorCollector(Errors)));
        builder.UseSetting("ConnectionStrings:Database", database ?? Unreachable);
        builder.UseSetting("PublicAddress", publicAddress);
        builder.UseSetting("Files:Folder", FilesFolder);
        builder.UseSetting("Files:MaxMegabytes", "2");
        builder.UseSetting("Files:ScannerAddress", scanner);
    }

    // Every test has its own database. Connections kept open for it would add up to the limit of Postgres.
    // They are found by the same connection string as in the app.
    public override async ValueTask DisposeAsync()
    {
        await base.DisposeAsync();
        await using var connection = new NpgsqlConnection(DataServices.TurnOffJit(database ?? Unreachable));
        NpgsqlConnection.ClearPool(connection);
        if (Directory.Exists(FilesFolder))
        {
            Directory.Delete(FilesFolder, recursive: true);
        }

        GC.SuppressFinalize(this);
    }
}
