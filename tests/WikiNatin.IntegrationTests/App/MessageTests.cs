using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Mvc.Testing;

namespace WikiNatin.IntegrationTests.App;

// The short message after something was saved.
public class MessageTests(PostgresFixture postgres) : IClassFixture<PostgresFixture>, IAsyncLifetime
{
    private TestApp app = null!;
    private HttpClient client = null!;

    public async Task InitializeAsync()
    {
        app = await postgres.StartAppAsync();
        client = app.CreateClient();
    }

    public async Task DisposeAsync() => await app.DisposeAsync();

    [Fact]
    public async Task Every_change_says_that_it_worked()
    {
        var space = await app.CreateSpaceAsync("Network");
        var section = await app.CreateSectionAsync(space, "Wi-Fi");
        var page = await app.CreatePageAsync(space, "Reset");

        Assert.Equal("Space created", await SubmitAsync("/spaces/new", ("Form.Name", "Servers")));
        Assert.Equal("Space saved", await SubmitAsync($"/spaces/edit/{space}", ("Form.Name", "Networks")));
        Assert.Equal("Section created", await SubmitAsync($"/sections/new/{space}", ("Form.Name", "Cables")));
        Assert.Equal("Section renamed", await SubmitAsync($"/sections/rename/{section}", ("Form.Name", "Wireless")));
        Assert.Equal("Page created", await SubmitAsync($"/pages/new/{space}", ("Form.Title", "Colors")));
        Assert.Equal("Page saved", await SubmitAsync(
            $"/pages/edit/{page}", ("RevisionNumber", "1"), ("Form.Title", "Restart")));
        Assert.Equal("Version restored", await SubmitAsync($"/pages/history/{page}/1", ("NewestNumber", "2")));
        Assert.Equal("Page deleted", await SubmitAsync($"/pages/delete/{page}"));
        Assert.Equal("Section deleted", await SubmitAsync($"/sections/delete/{section}"));
        Assert.Equal("Space deleted", await SubmitAsync($"/spaces/delete/{space}"));
    }

    [Fact]
    public async Task Message_is_shown_only_once()
    {
        var saved = await client.SubmitFormAsync("/spaces/new", ("Form.Name", "Network"));
        Assert.Equal("Space created", GetMessage(await saved.Content.ReadAsStringAsync()));

        Assert.Null(GetMessage(await client.GetStringAsync(saved.RequestMessage!.RequestUri)));
    }

    [Fact]
    public async Task Another_tab_does_not_take_the_message()
    {
        var space = await app.CreateSpaceAsync("Network");
        var other = await app.CreatePageAsync(space, "Router");
        var tab = app.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        var saved = await tab.SubmitFormAsync($"/spaces/edit/{space}", ("Form.Name", "Networks"));
        var page = saved.Headers.Location!.ToString();

        // One browser, so with the same cookies. The last is under the address of the message.
        foreach (var address in new[] { "/", "/spaces", $"/pages/{other}", $"{page}/x" })
        {
            Assert.Null(GetMessage(await tab.GetStringAsync(address)));
        }

        Assert.Equal("Space saved", GetMessage(await tab.GetStringAsync(page)));
        Assert.Null(GetMessage(await tab.GetStringAsync(page)));
    }

    [Theory]
    [InlineData("Call%20/account%20")]
    [InlineData("Nothing.Here%20/account%20")]
    [InlineData("Pages.Saved")]
    [InlineData("Pages.Saved%20/account")]
    [InlineData("Pages.Saved%20account%20")]
    [InlineData("Pages.Saved%20/%2500%20")]
    [InlineData("Pages.Saved%20/account%25zz%20")]
    [InlineData("%20/account%20")]
    [InlineData("")]
    public async Task Cookie_that_someone_made_up_shows_nothing(string cookie)
    {
        client.DefaultRequestHeaders.Add("Cookie", $"Message={cookie}");

        Assert.Null(GetMessage(await client.GetStringAsync("/account")));
    }

    [Fact]
    public async Task Refused_save_shows_no_message()
    {
        var page = await app.CreatePageAsync(await app.CreateSpaceAsync("Network"), "Reset");

        Assert.Null(await SubmitAsync("/spaces/new", ("Form.Name", " ")));
        Assert.Null(await SubmitAsync($"/pages/edit/{page}", ("RevisionNumber", "0"), ("Form.Title", "Conflict")));
        Assert.Null(GetMessage(await client.GetStringAsync("/")));
    }

    private async Task<string?> SubmitAsync(string address, params (string, string)[] fields) =>
        GetMessage(await (await client.SubmitFormAsync(address, fields)).Content.ReadAsStringAsync());

    private static string? GetMessage(string html)
    {
        var match = Regex.Match(html, "(?s)<div class=\"message\".*?<span>([^<]*)</span>.*?</div>");
        return match.Success ? match.Groups[1].Value : null;
    }
}
