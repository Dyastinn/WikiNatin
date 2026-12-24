using System.Net;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using WikiNatin.Data;
using WikiNatin.Web.Infrastructure;

namespace WikiNatin.IntegrationTests.App;

public class ErrorPageTests(PostgresFixture postgres) : IClassFixture<PostgresFixture>
{
    [Theory]
    [InlineData("/nothing-here")]
    [InlineData("/pages/999")]
    [InlineData("/files/999")]
    [InlineData("/error")]
    public async Task Missing_page_says_so(string address)
    {
        await using var app = await postgres.StartAppAsync();

        var response = await app.CreateClient().GetAsync(address);

        var html = await response.Content.ReadAsStringAsync();
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Contains("<h1>Page not found</h1>", html);
        Assert.Contains("href=\"/\"", html);
        Assert.Empty(app.Errors);
    }

    // Otherwise someone could find out which pages exist.
    [Fact]
    public async Task Hidden_page_looks_the_same_as_a_missing_one()
    {
        await using var app = await postgres.StartAppAsync();
        var page = await app.CreatePageAsync(await app.CreateSpaceAsync("Secret space"), "Secret page");
        var client = app.CreateSignedOutClient();
        client.DefaultRequestHeaders.Add("Cookie", await app.CreateUserAsync("Ana"));

        var hidden = await client.GetAsync($"/pages/{page}");
        var missing = await client.GetAsync("/pages/999");

        Assert.Equal(HttpStatusCode.NotFound, hidden.StatusCode);
        Assert.Equal(await missing.ReadWithoutTokenAsync(), await hidden.ReadWithoutTokenAsync());
    }

    [Fact]
    public async Task Refused_page_says_so()
    {
        await using var app = await postgres.StartAppAsync();
        var client = app.CreateSignedOutClient();
        client.DefaultRequestHeaders.Add("Cookie", await app.CreateUserAsync("Ana"));

        var response = await client.GetAsync("/users");

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Contains("do this</h1>", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Form_without_its_token_is_refused_with_the_page()
    {
        await using var app = await postgres.StartAppAsync();

        var response = await app.CreateClient().PostAsync("/spaces/new", new FormUrlEncodedContent([new("Form.Name", "Network")]));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains("work</h1>", await response.Content.ReadAsStringAsync());
    }

    [Theory]
    [InlineData("GET")]
    [InlineData("POST")]
    public async Task Failure_shows_a_number_that_is_in_the_log_and_no_details(string method)
    {
        await using var app = await postgres.StartAppAsync(environment: "Production");
        var page = await app.CreatePageAsync(await app.CreateSpaceAsync("Network"), "Reset");
        var client = app.CreateClient();
        var address = method == "GET" ? $"/pages/{page}" : $"/pages/delete/{page}";
        var form = await client.AddTokenAsync($"/pages/delete/{page}", []);
        await BreakAsync(app);

        var response = await client.SendAsync(new HttpRequestMessage(new HttpMethod(method), address)
        {
            Content = method == "GET" ? null : new FormUrlEncodedContent(form),
        });

        var html = await response.Content.ReadAsStringAsync();
        Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
        Assert.Contains("<h1>Something went wrong</h1>", html);
        Assert.DoesNotContain("nodes", html);
        Assert.DoesNotContain("Exception", html);
        Assert.Contains("default-src 'self'", Assert.Single(response.Headers.GetValues("Content-Security-Policy")));
        Assert.Equal("nosniff", Assert.Single(response.Headers.GetValues("X-Content-Type-Options")));
        var number = Regex.Match(html, "<code>([^<]+)</code>").Groups[1].Value;
        Assert.Contains(app.Errors, error => number != "" && error.StartsWith($"Error {number}: PostgresException on /Pages/")
            && error.Contains($"item {page}"));
    }

    // The filters before each page would otherwise lead back to the page that fails, without an end.
    [Fact]
    public async Task Failure_during_setup_shows_the_page()
    {
        await using var app = await postgres.StartAppAsync(isSetUp: false, environment: "Production");
        await using var scope = app.Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<WikiDbContext>().Database
            .ExecuteSqlAsync($"ALTER TABLE users RENAME TO broken");

        var response = await app.CreateSignedOutClient(followsRedirects: false).GetAsync("/setup");

        Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
        Assert.Contains("<h1>Something went wrong</h1>", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Someone_with_a_temporary_password_also_sees_the_page()
    {
        await using var app = await postgres.StartAppAsync(environment: "Production");
        await using var scope = app.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<WikiDbContext>();
        await db.Users.ExecuteUpdateAsync(set => set.SetProperty(user => user.MustChangePassword, true));

        var response = await app.CreateClient().GetAsync("/nothing-here");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Contains("<h1>Page not found</h1>", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task New_install_starts_without_errors_in_the_log()
    {
        await using var app = await postgres.StartAppAsync(isNew: true);

        await app.CreateClient().GetStringAsync("/");

        Assert.Empty(app.Errors);
    }

    [Fact]
    public async Task Version_is_only_in_settings()
    {
        await using var app = await postgres.StartAppAsync();
        var admin = app.CreateClient();
        var cora = app.CreateSignedOutClient();
        cora.DefaultRequestHeaders.Add("Cookie", await app.CreateUserAsync("Cora"));

        Assert.Contains($"WikiNatin {AppVersion.Text}</dd>", await admin.GetStringAsync("/settings/about"));
        Assert.Contains("href=\"/settings/about\"", await admin.GetStringAsync("/users"));
        Assert.DoesNotContain(AppVersion.Text, await admin.GetStringAsync("/"));
        Assert.Equal(HttpStatusCode.Forbidden, (await cora.GetAsync("/settings/about")).StatusCode);
        Assert.DoesNotContain(AppVersion.Text, await app.CreateSignedOutClient().GetStringAsync("/settings/about"));
    }

    private static async Task BreakAsync(TestApp app)
    {
        await using var scope = app.Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<WikiDbContext>().Database
            .ExecuteSqlAsync($"ALTER TABLE nodes RENAME TO broken");
    }
}
