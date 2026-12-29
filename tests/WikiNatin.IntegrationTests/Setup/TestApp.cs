using System.Collections.Concurrent;
using System.Net;
using System.Security.Cryptography;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Npgsql;
using WikiNatin.Data;
using WikiNatin.Web.Features.Files;
using WikiNatin.Web.Features.RecycleBin;
using WikiNatin.Web.Infrastructure;

namespace WikiNatin.IntegrationTests;

// The real app with its own database setting, so tests never touch a developer's database.
// Without a connection string, the database is unreachable. With idle, it doesn't stop when its test ends, but waits there
// for the next one (PostgresFixture).
public class TestApp(
    string? database = null,
    string environment = "Development",
    string? publicAddress = null,
    string? scanner = null,
    int? mailPort = null,
    ConcurrentBag<TestApp>? idle = null,
    bool isBehindProxy = true,
    FakeCompany? company = null,
    bool hasWindowsLogin = false)
    : WebApplicationFactory<Program>
{
    private const string Unreachable = "Host=127.0.0.1;Port=1;Database=none;Username=none;Password=none";

    // False while it waits for the next test.
    private int isInUse = 1;

    public string? Database => database;

    // What the app logged as an error, or worse.
    public ConcurrentQueue<string> Errors { get; } = new();

    // Uploads of this app. Removed when the test ends.
    public string FilesFolder { get; } = Path.Combine(Path.GetTempPath(), $"wikinatin-test-{Guid.NewGuid():N}");

    // Sent by every client, so tests are signed in as this user. Null when nobody is.
    public string? SignInCookie { get; set; }

    // The user of that cookie. An Admin.
    public long AdminId { get; set; }

    // Where the requests come from. Another one for each test, because an app remembers the tries of an address.
    public IPAddress Visitor { get; set; } = NewVisitor();

    // For the test that takes it out of idle.
    public void StartUsing()
    {
        Interlocked.Exchange(ref isInUse, 1);
        Visitor = NewVisitor();
    }

    // Private, so the app reads what a proxy at this address says.
    private static IPAddress NewVisitor() => new([10, .. RandomNumberGenerator.GetBytes(3)]);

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
        builder.UseSetting("BehindProxy", $"{isBehindProxy}");
        builder.UseSetting("CheckForUpdates", "false"); // Tests don't need the internet.
        builder.UseSetting("Files:Folder", FilesFolder);
        builder.UseSetting("Files:MaxMegabytes", "2");
        builder.UseSetting("Files:ScannerAddress", scanner);
        if (mailPort is not null)
        {
            builder.UseSetting("Mail:Host", "127.0.0.1");
            builder.UseSetting("Mail:Port", $"{mailPort}");
            builder.UseSetting("Mail:From", "wiki@example.com");
            builder.UseSetting("Mail:Security", "None");
        }

        if (company is not null)
        {
            builder.UseSetting("CompanyLogin:Name", "Example Co");
            builder.UseSetting("CompanyLogin:Authority", FakeCompany.Authority);
            builder.UseSetting("CompanyLogin:ClientId", FakeCompany.ClientId);
            builder.UseSetting("CompanyLogin:ClientSecret", FakeCompany.ClientSecret);
            builder.ConfigureTestServices(services =>
                services.Configure<OpenIdConnectOptions>(CompanyLogin.Scheme, options => options.BackchannelHttpHandler = company));
        }

        if (hasWindowsLogin)
        {
            builder.UseSetting("WindowsLogin", "true");
            builder.ConfigureTestServices(FakeWindows.Add);
        }

        builder.ConfigureTestServices(services => services.AddSingleton<IStartupFilter>(new VisitorFilter(this)));
        if (idle is not null)
        {
            // They start after a minute. An app of one test never gets that old, but this one would change the data of
            // whatever test has it then. Tests call the handlers instead.
            builder.ConfigureTestServices(services =>
            {
                foreach (var worker in services.Where(service =>
                    service.ImplementationType == typeof(FileCleanUpWorker) || service.ImplementationType == typeof(RecycleBinWorker)).ToList())
                {
                    services.Remove(worker);
                }
            });
        }
    }

    // Every test has its own database. Connections kept open for it would add up to the limit of Postgres.
    // They are found by the same connection string as in the app.
    public override async ValueTask DisposeAsync()
    {
        // Twice must not put it in idle twice, because then two tests get it.
        if (Interlocked.Exchange(ref isInUse, 0) == 0)
        {
            return;
        }

        if (idle is null)
        {
            await base.DisposeAsync();
            GC.SuppressFinalize(this);
        }

        await using var connection = new NpgsqlConnection(DataServices.TurnOffJit(database ?? Unreachable));
        NpgsqlConnection.ClearPool(connection);
        if (Directory.Exists(FilesFolder))
        {
            Directory.Delete(FilesFolder, recursive: true);
        }

        SignInCookie = null;
        AdminId = 0;
        Errors.Clear();
        idle?.Add(this);
    }

    // Requests in tests don't come over the network, so they have no address.
    private class VisitorFilter(TestApp test) : IStartupFilter
    {
        public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next) => app =>
        {
            app.Use((context, following) =>
            {
                context.Connection.RemoteIpAddress = test.Visitor;
                return following(context);
            });
            next(app);
        };
    }
}
