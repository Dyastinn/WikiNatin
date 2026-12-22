using System.Net;
using Microsoft.AspNetCore.Mvc.Testing;

namespace WikiNatin.IntegrationTests.App;

public class PublicAddressTests(PostgresFixture postgres) : IClassFixture<PostgresFixture>
{
    private const string Address = "https://wiki.example.com";

    [Fact]
    public async Task With_https_every_cookie_is_only_for_https()
    {
        await using var app = await postgres.StartAppAsync(isSetUp: false, environment: "Production", publicAddress: Address);
        var client = app.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new(Address), AllowAutoRedirect = false });

        var cookies = await GetCookiesAsync(client);

        Assert.All(cookies, cookie => Assert.Contains("; secure", cookie));
        Assert.All(cookies, cookie => Assert.Contains("; httponly", cookie));
        Assert.All(cookies, cookie => Assert.Matches("; samesite=(lax|strict)", cookie));
        Assert.Equal("max-age=31536000", Assert.Single((await client.GetAsync("/")).Headers.GetValues("Strict-Transport-Security")));
    }

    // Such as on http://localhost, to try it out. A cookie only for HTTPS would never come back.
    [Fact]
    public async Task Without_https_signing_in_still_works()
    {
        await using var app = await postgres.StartAppAsync(isSetUp: false, environment: "Production");
        var client = app.CreateSignedOutClient(followsRedirects: false);

        var cookies = await GetCookiesAsync(client);

        Assert.All(cookies, cookie => Assert.DoesNotContain("; secure", cookie));
        Assert.All(cookies, cookie => Assert.Contains("; httponly", cookie));
        var home = await client.GetAsync("/");
        Assert.Equal(HttpStatusCode.OK, home.StatusCode);
        Assert.False(home.Headers.Contains("Strict-Transport-Security"));
    }

    [Fact]
    public async Task Request_with_another_name_gets_no_link_to_it()
    {
        await using var app = await postgres.StartAppAsync(publicAddress: Address);
        var client = app.CreateSignedOutClient(followsRedirects: false);
        client.DefaultRequestHeaders.Host = "evil.example.org";

        var response = await client.GetAsync("/users");

        Assert.StartsWith($"{Address}/signin", response.Headers.Location!.ToString());
    }

    [Theory]
    [InlineData("http://wiki.example.com")]
    [InlineData("wiki.example.com")]
    [InlineData("https://example.com/wiki")]
    public void Wrong_address_stops_the_app_and_says_why(string address)
    {
        using var app = new TestApp(publicAddress: address);

        var error = Assert.Throws<InvalidOperationException>(() => app.CreateClient());

        Assert.Contains("PUBLIC_ADDRESS must be like", error.Message);
    }

    // Goes through setup, which sets the cookies for the form, for signing in and for the message.
    private static async Task<List<string>> GetCookiesAsync(HttpClient client)
    {
        var cookies = new List<string>();
        var page = await client.GetAsync("/setup");
        cookies.AddRange(page.Headers.GetValues("Set-Cookie"));
        var saved = await client.SubmitFormAsync("/setup", ("Form.Name", "Ana"), ("Form.Email", "ana@example.com"),
            ("Form.Password", "correct horse battery"), ("Form.RepeatPassword", "correct horse battery"));
        Assert.Equal(HttpStatusCode.Redirect, saved.StatusCode);
        cookies.AddRange(saved.Headers.GetValues("Set-Cookie"));
        saved = await client.SubmitFormAsync("/spaces/new", ("Form.Name", "Network"));
        cookies.AddRange(saved.Headers.GetValues("Set-Cookie"));
        Assert.Contains(cookies, cookie => cookie.StartsWith("wikinatin-sign-in="));
        Assert.True(cookies.Count >= 3);
        return cookies;
    }
}
