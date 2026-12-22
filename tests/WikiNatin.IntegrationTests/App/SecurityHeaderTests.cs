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
        await client.UploadAsync($"/pages/attach/{page}", "notes.txt", "Hello"u8.ToArray());

        var refused = await client.PostAsync("/spaces/new", null);
        var download = await client.GetAsync($"/files/1");

        Assert.Equal((HttpStatusCode.BadRequest, HttpStatusCode.OK), (refused.StatusCode, download.StatusCode));
        AssertHasHeaders(refused);
        AssertHasHeaders(download);
    }

    private static void AssertHasHeaders(HttpResponseMessage response)
    {
        Assert.DoesNotContain("unsafe", Assert.Single(response.Headers.GetValues("Content-Security-Policy")));
        Assert.Equal("nosniff", Assert.Single(response.Headers.GetValues("X-Content-Type-Options")));
        Assert.Equal("same-origin", Assert.Single(response.Headers.GetValues("Referrer-Policy")));
        Assert.Equal("same-origin", Assert.Single(response.Headers.GetValues("Cross-Origin-Resource-Policy")));
        Assert.Equal("same-origin", Assert.Single(response.Headers.GetValues("Cross-Origin-Opener-Policy")));
        Assert.StartsWith("camera=()", Assert.Single(response.Headers.GetValues("Permissions-Policy")));
        Assert.False(response.Headers.Contains("Server"));
    }
}
