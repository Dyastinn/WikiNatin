using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;

namespace WikiNatin.IntegrationTests;

// The real app with its own database setting, so tests never touch a developer's database.
// Without a connection string, the database is unreachable.
public class TestApp(string? database = null, string environment = "Development") : WebApplicationFactory<Program>
{
    private const string Unreachable = "Host=127.0.0.1;Port=1;Database=none;Username=none;Password=none";

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment(environment);
        builder.UseSetting("ConnectionStrings:Database", database ?? Unreachable);
    }
}
