using System.Net;

namespace WikiNatin.IntegrationTests.App;

public class SecurityHeaderTests(PostgresFixture postgres) : IClassFixture<PostgresFixture>
{
    [Theory]
    [InlineData("/", HttpStatusCode.OK)]
    [InlineData("/css/base.css", HttpStatusCode.OK)]
    [InlineData("/health", HttpStatusCode.OK)]
    [InlineData("/nothing-here", HttpStatusCode.NotFound)]
    [InlineData("/setup", HttpStatusCode.NotFound)]
    [InlineData("/users", HttpStatusCode.Redirect)] // Signed out.
    public async Task Every_response_has_the_security_headers(string path, HttpStatusCode status)
    {
        await using var app = await postgres.StartAppAsync();
        var client = status == HttpStatusCode.Redirect ? app.CreateSignedOutClient(followsRedirects: false) : app.CreateClient();

        var response = await client.GetAsync(path);

        Assert.Equal(status, response.StatusCode);
        AssertHasHeaders(response);
        Assert.Contains("default-src 'self'", Assert.Single(response.Headers.GetValues("Content-Security-Policy")));
    }

    [Fact]
    public async Task Refused_form_and_downloaded_file_have_them_too()
    {
        await using var app = await postgres.StartAppAsync();
        var client = app.CreateClient();
        var page = await app.CreatePageAsync(await app.CreateSpaceAsync("Network"), "Reset");
        await client.AttachAsync(page, "notes.txt", "Hello"u8.ToArray());

        var refused = await client.PostAsync("/spaces/new", null);
        var download = await client.GetAsync($"/files/1");

        Assert.Equal((HttpStatusCode.BadRequest, HttpStatusCode.OK), (refused.StatusCode, download.StatusCode));
        AssertHasHeaders(refused);
        AssertHasHeaders(download);
    }

    [Fact]
    public async Task Crawlers_are_asked_to_stay_away()
    {
        await using var app = await postgres.StartAppAsync();

        var rules = await app.CreateSignedOutClient(followsRedirects: false).GetStringAsync("/robots.txt");

        Assert.Contains("User-agent: *\nDisallow: /\n", rules);
    }

    // Otherwise, after an update a browser could use a new page with an old script.
    [Fact]
    public async Task Browser_asks_each_time_whether_a_script_changed()
    {
        await using var app = await postgres.StartAppAsync();
        var client = app.CreateClient();

        var first = await client.GetAsync("/js/editor-images.js");
        var request = new HttpRequestMessage(HttpMethod.Get, "/js/editor-images.js");
        request.Headers.IfNoneMatch.Add(first.Headers.ETag!);

        Assert.True(first.Headers.CacheControl!.NoCache);
        Assert.Equal(HttpStatusCode.NotModified, (await client.SendAsync(request)).StatusCode);
    }

    private static void AssertHasHeaders(HttpResponseMessage response)
    {
        Assert.DoesNotContain("unsafe", Assert.Single(response.Headers.GetValues("Content-Security-Policy")));
        Assert.Equal("nosniff", Assert.Single(response.Headers.GetValues("X-Content-Type-Options")));
        Assert.Equal("same-origin", Assert.Single(response.Headers.GetValues("Referrer-Policy")));
        Assert.Equal("same-origin", Assert.Single(response.Headers.GetValues("Cross-Origin-Resource-Policy")));
        Assert.Equal("same-origin", Assert.Single(response.Headers.GetValues("Cross-Origin-Opener-Policy")));
        Assert.StartsWith("camera=()", Assert.Single(response.Headers.GetValues("Permissions-Policy")));
        Assert.StartsWith("noindex", Assert.Single(response.Headers.GetValues("X-Robots-Tag")));
        Assert.False(response.Headers.Contains("Server"));
    }
}
