using System.Net;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;

namespace WikiNatin.IntegrationTests.App;

public class SignInRequiredTests(PostgresFixture postgres) : IClassFixture<PostgresFixture>
{
    private static readonly string[] Open = ["/error", "/forgot-password", "/health", "/reset-password", "/setup", "/signin", "/signin/company", "/signin/windows"];

    // Finds the addresses in the app itself, so a new page is covered without writing a test.
    [Fact]
    public async Task Every_address_except_a_few_leads_to_sign_in()
    {
        await using var app = await postgres.StartAppAsync();
        var client = app.CreateSignedOutClient(followsRedirects: false);
        var addresses = app.Services.GetServices<EndpointDataSource>()
            .SelectMany(source => source.Endpoints)
            .OfType<RouteEndpoint>()
            .Select(endpoint => "/" + Regex.Replace(endpoint.RoutePattern.RawText!.Trim('/'), "\\{([^}]*)\\}",
                parameter => parameter.Value.Contains('?') ? "" : "1").Trim('/'))
            .Distinct()
            .ToList();

        Assert.Superset(Open.ToHashSet(), addresses.ToHashSet());
        Assert.True(addresses.Count > 20);
        foreach (var address in addresses.Except(Open))
        {
            foreach (var method in new[] { HttpMethod.Get, HttpMethod.Post })
            {
                var response = await client.SendAsync(new HttpRequestMessage(method, address));

                Assert.Equal((address, method, HttpStatusCode.Redirect), (address, method, response.StatusCode));
                Assert.StartsWith("/signin", new Uri(client.BaseAddress!, response.Headers.Location!).AbsolutePath);
            }
        }
    }

    [Fact]
    public async Task Sign_in_leads_back_to_the_page_someone_wanted()
    {
        await using var app = await postgres.StartAppAsync();
        var space = await app.CreateSpaceAsync("Secret");
        var client = app.CreateSignedOutClient();

        var response = await client.GetAsync($"/spaces/{space}?p=2");

        var html = await response.Content.ReadAsStringAsync();
        Assert.Equal($"/signin?returnUrl=%2Fspaces%2F{space}%3Fp%3D2", response.RequestMessage!.RequestUri!.PathAndQuery);
        Assert.DoesNotContain("Secret", html);
        Assert.DoesNotContain("New space", html);
    }

    // A piece of the page would otherwise be replaced by the whole sign-in page.
    [Fact]
    public async Task Request_from_htmx_reloads_the_page_instead()
    {
        await using var app = await postgres.StartAppAsync();
        var client = app.CreateSignedOutClient(followsRedirects: false);
        client.DefaultRequestHeaders.Add("HX-Request", "true");

        var response = await client.GetAsync("/sections/tree/1");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Equal("true", Assert.Single(response.Headers.GetValues("HX-Refresh")));
    }

    // Uploads can be big, but not from someone who isn't signed in.
    [Fact]
    public async Task Big_request_needs_signing_in()
    {
        await using var app = await postgres.StartAppAsync();
        var client = app.CreateSignedOutClient(followsRedirects: false);

        foreach (var address in new[] { "/signin", "/forgot-password", "/reset-password", "/files/add?space=1" })
        {
            var refused = await client.PostAsync(address, new MultipartFormDataContent { { new ByteArrayContent(new byte[70_000]), "Upload", "a.txt" } });

            Assert.Equal((address, HttpStatusCode.RequestEntityTooLarge), (address, refused.StatusCode));
            Assert.Contains("Go back and try again.", await refused.Content.ReadAsStringAsync());
        }
    }

    [Fact]
    public async Task Styles_and_health_are_open()
    {
        await using var app = await postgres.StartAppAsync();
        var client = app.CreateSignedOutClient(followsRedirects: false);

        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/css/base.css")).StatusCode);
        Assert.Equal("Healthy", await client.GetStringAsync("/health"));
    }
}
