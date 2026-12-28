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

    // Otherwise everyone would share the address of the proxy, and one of them could stop the rest from signing in.
    [Fact]
    public async Task Tries_count_for_the_visitor_that_the_proxy_names()
    {
        await using var app = await postgres.StartAppAsync(publicAddress: Address);

        for (var attempt = 1; attempt <= 20; attempt++)
        {
            // Someone can put anything in front of what the proxy adds.
            Assert.Equal(HttpStatusCode.OK, await TryAsync($"198.51.100.{attempt}, 203.0.113.1"));
        }

        Assert.Equal(HttpStatusCode.TooManyRequests, await TryAsync("198.51.100.99, 203.0.113.1"));
        Assert.Equal(HttpStatusCode.OK, await TryAsync("203.0.113.2"));

        async Task<HttpStatusCode> TryAsync(string visitors)
        {
            var client = app.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new(Address) });
            client.DefaultRequestHeaders.Remove("Cookie");
            client.DefaultRequestHeaders.Add("X-Forwarded-For", visitors);
            return (await client.SubmitFormAsync("/signin", ("Form.Email", "nobody@example.com"), ("Form.Password", "wrong"))).StatusCode;
        }
    }

    // Without a proxy, a visitor could give themselves another address for each try.
    [Fact]
    public async Task Without_https_nobody_can_choose_their_address()
    {
        await using var app = await postgres.StartAppAsync();
        var client = app.CreateSignedOutClient();
        HttpStatusCode last = default;

        for (var attempt = 1; attempt <= 21; attempt++)
        {
            client.DefaultRequestHeaders.Remove("X-Forwarded-For");
            client.DefaultRequestHeaders.Add("X-Forwarded-For", $"203.0.113.{attempt}");
            last = (await client.SubmitFormAsync("/signin", ("Form.Email", "nobody@example.com"), ("Form.Password", "wrong"))).StatusCode;
        }

        Assert.Equal(HttpStatusCode.TooManyRequests, last);
    }

    // In IIS, which does the HTTPS itself. The address of the test is in the network of the office, like a colleague's.
    [Fact]
    public async Task Without_a_proxy_nobody_can_choose_their_address()
    {
        await using var app = await postgres.StartAppAsync(publicAddress: Address, isBehindProxy: false);
        var client = app.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new(Address) });
        client.DefaultRequestHeaders.Remove("Cookie");
        HttpStatusCode last = default;

        for (var attempt = 1; attempt <= 21; attempt++)
        {
            client.DefaultRequestHeaders.Remove("X-Forwarded-For");
            client.DefaultRequestHeaders.Add("X-Forwarded-For", $"203.0.113.{attempt}");
            last = (await client.SubmitFormAsync("/signin", ("Form.Email", "nobody@example.com"), ("Form.Password", "wrong"))).StatusCode;
        }

        Assert.Equal(HttpStatusCode.TooManyRequests, last);
    }

    [Theory]
    [InlineData("/pages/5?q=a%20b", $"{Address}/pages/5?q=a%20b")]
    [InlineData("//evil.example.org/x", $"{Address}//evil.example.org/x")]
    public async Task Without_a_proxy_http_goes_to_the_https_address(string path, string expected)
    {
        await using var app = await postgres.StartAppAsync(publicAddress: Address, isBehindProxy: false);
        var client = app.CreateSignedOutClient(followsRedirects: false);

        var response = await client.GetAsync($"http://evil.example.org{path}");

        Assert.Equal(HttpStatusCode.TemporaryRedirect, response.StatusCode);
        Assert.Equal(expected, response.Headers.Location!.OriginalString);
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
