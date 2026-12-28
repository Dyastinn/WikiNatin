using System.Net;
using System.Text.RegularExpressions;

namespace WikiNatin.IntegrationTests.Sections;

// What each row of a space or section says about its page or section.
public class ContentsTests(PostgresFixture postgres) : IClassFixture<PostgresFixture>, IAsyncLifetime
{
    private TestApp app = null!;
    private HttpClient client = null!;
    private long space;

    public async Task InitializeAsync()
    {
        app = await postgres.StartAppAsync();
        client = app.CreateClient();
        space = await app.CreateSpaceAsync("Network");
    }

    public async Task DisposeAsync() => await app.DisposeAsync();

    [Fact]
    public async Task Page_shows_the_start_of_its_newest_text_and_its_last_save()
    {
        await client.SubmitFormAsync($"/pages/new/{space}", ("Form.Title", "Intro"), ("Form.Html", "<p>Old text</p>"));
        var id = Regex.Match(await GetSpaceAsync(), "href=\"/pages/(\\d+)/intro\"").Groups[1].Value;
        await client.SubmitFormAsync($"/pages/edit/{id}", ("RevisionNumber", "1"), ("Form.Title", "Intro"), ("Form.Html", "<h2>Start</h2><p>New text</p>"));

        var html = await GetSpaceAsync();

        Assert.Equal("Start\nNew text", GetPreview(html));
        Assert.DoesNotContain("Old text", html);
        Assert.Matches("Updated <time datetime=\"[^\"]+\" data-relative", html);
    }

    [Theory]
    [InlineData(160, false)]
    [InlineData(161, true)]
    public async Task Long_text_is_cut(int length, bool isCut)
    {
        await client.SubmitFormAsync(
            $"/pages/new/{space}", ("Form.Title", "Long"), ("Form.Html", $"<p>{new string('a', length)}</p>"));

        Assert.Equal(new string('a', 160) + (isCut ? "…" : ""), GetPreview(await GetSpaceAsync()));
    }

    [Fact]
    public async Task Text_is_shown_as_text()
    {
        await client.SubmitFormAsync(
            $"/pages/new/{space}", ("Form.Title", "Code"), ("Form.Html", "<p>&lt;script&gt;alert(1)&lt;/script&gt;</p>"));

        var html = await GetSpaceAsync();

        Assert.DoesNotContain("<script>alert", html);
        Assert.Equal("<script>alert(1)</script>", GetPreview(html));
    }

    [Fact]
    public async Task Page_without_text_has_no_preview()
    {
        await client.SubmitFormAsync($"/pages/new/{space}", ("Form.Title", "Empty page"));

        Assert.DoesNotContain("row-preview", await GetSpaceAsync());
    }

    [Fact]
    public async Task Section_shows_how_many_items_are_directly_in_it()
    {
        var section = await app.CreateSectionAsync(space, "Wi-Fi");
        Assert.Contains("<small>Empty</small>", await GetSpaceAsync());

        var inner = await app.CreateSectionAsync(space, "Rooms", section);
        await app.CreatePageAsync(space, "Deeper", inner);
        Assert.Contains("<small>1 item</small>", await GetSpaceAsync());

        var page = await app.CreatePageAsync(space, "Setup", section);
        Assert.Contains("<small>2 items</small>", await GetSpaceAsync());

        await client.SubmitFormAsync($"/pages/delete/{page}");
        Assert.Contains("<small>1 item</small>", await GetSpaceAsync());
    }

    private Task<string> GetSpaceAsync() => client.GetStringAsync($"/spaces/{space}");

    private static string GetPreview(string html) => WebUtility.HtmlDecode(
        Regex.Match(html, "<small class=\"row-preview\">([^<]*)</small>").Groups[1].Value);
}
