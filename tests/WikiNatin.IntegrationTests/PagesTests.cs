using System.Net;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using WikiNatin.Data;
using WikiNatin.Web.Features.Pages;
using WikiNatin.Web.Features.Shared;
using WikiNatin.Web.Features.Spaces;

namespace WikiNatin.IntegrationTests;

[Collection(PostgresCollection.Name)]
public class PagesTests(PostgresFixture postgres) : IAsyncLifetime
{
    private TestApp app = null!;
    private HttpClient client = null!;
    private long spaceId;

    public async Task InitializeAsync()
    {
        app = await postgres.StartAppAsync();
        client = app.CreateClient();
        spaceId = await CreateSpaceAsync("Network");
    }

    public async Task DisposeAsync() => await app.DisposeAsync();

    [Fact]
    public async Task Created_page_opens_and_is_listed_in_its_space()
    {
        var response = await client.SubmitFormAsync(
            $"/pages/new/{spaceId}", ("Form.Title", " Reset the router "), ("Form.Html", "<h2>Steps</h2><p>Unplug it.</p>"));

        var page = await response.Content.ReadAsStringAsync();
        var space = await client.GetStringAsync($"/spaces/{spaceId}");
        Assert.Contains("<h1>Reset the router</h1>", page);
        Assert.Contains("<h2>Steps</h2><p>Unplug it.</p>", page);
        Assert.Contains("Last edited by Unknown on", page);
        Assert.Contains(">Network</a>", page);
        Assert.Contains("/reset-the-router\">Reset the router</a>", space);
    }

    [Fact]
    public async Task First_revision_is_saved_with_title_and_plain_text()
    {
        await CreatePageAsync("Reset", "<h2>Steps</h2><p>Unplug it.</p>");

        var revision = Assert.Single(await GetRevisionsAsync());
        Assert.Equal(1, revision.Number);
        Assert.Equal("Reset", revision.Title);
        Assert.Equal("Steps\nUnplug it.", revision.PlainText);
    }

    [Fact]
    public async Task Dangerous_html_posted_without_the_editor_is_never_saved()
    {
        await client.SubmitFormAsync(
            $"/pages/new/{spaceId}",
            ("Form.Title", "<script>alert(1)</script>"),
            ("Form.Html", "<p onclick=\"alert(1)\">Hi</p><script>alert(1)</script><a href=\"javascript:alert(1)\">x</a>"));

        var revision = Assert.Single(await GetRevisionsAsync());
        Assert.Equal("<p>Hi</p><a>x</a>", revision.Html);
        foreach (var address in new[] { $"/pages/{revision.NodeId}", $"/spaces/{spaceId}" })
        {
            Assert.DoesNotContain("<script>alert", await client.GetStringAsync(address));
        }
    }

    [Theory]
    [InlineData("", "", "Enter a title.")]
    [InlineData("Deep", "<div>", "nested too deeply")]
    public async Task Bad_input_is_refused_and_nothing_is_saved(string title, string repeated, string message)
    {
        var html = "<p>Kept text</p>" + string.Concat(Enumerable.Repeat(repeated, 200));

        var response = await client.SubmitFormAsync(
            $"/pages/new/{spaceId}", ("Form.Title", title), ("Form.Html", html));

        var page = await response.Content.ReadAsStringAsync();
        Assert.Contains(message, page);
        Assert.Contains("Kept text", page);
        Assert.Empty(await GetRevisionsAsync());
    }

    [Fact]
    public async Task Too_long_input_is_refused()
    {
        var response = await client.SubmitFormAsync(
            $"/pages/new/{spaceId}", ("Form.Title", new string('a', 201)), ("Form.Html", new string('a', 500_001)));

        var page = await response.Content.ReadAsStringAsync();
        Assert.Contains("The title can have up to 200 characters.", page);
        Assert.Contains("The content is too long.", page);
        Assert.Empty(await GetRevisionsAsync());
    }

    [Fact]
    public async Task Null_character_is_refused_in_the_title_and_harmless_in_the_content()
    {
        var address = $"/pages/new/{spaceId}";
        var refused = await client.SubmitMultipartFormAsync(address, ("Form.Title", "a\0b"), ("Form.Html", ""));
        await client.SubmitMultipartFormAsync(address, ("Form.Title", "Reset"), ("Form.Html", "<p>a\0b</p>"));

        Assert.Contains("This text has a character", await refused.Content.ReadAsStringAsync());
        Assert.DoesNotContain('\0', Assert.Single(await GetRevisionsAsync()).Html);
    }

    [Fact]
    public async Task Page_opens_with_a_wrong_slug()
    {
        var id = await CreatePageAsync("Reset", "<p>Hi</p>");

        Assert.Contains("<h1>Reset</h1>", await client.GetStringAsync($"/pages/{id}/something-else"));
    }

    [Theory]
    [InlineData("/pages/999")]
    [InlineData("/pages/new/999")]
    public async Task Missing_page_or_space_returns_404(string address) =>
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync(address)).StatusCode);

    [Fact]
    public async Task Deleting_a_space_deletes_its_pages()
    {
        var id = await CreatePageAsync("Reset", "<p>Hi</p>");
        var otherSpace = await CreateSpaceAsync("Servers");
        var otherPage = await CreatePageAsync("Racks", "<p>Hi</p>", otherSpace);

        await client.SubmitFormAsync($"/spaces/delete/{spaceId}");

        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync($"/pages/{id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync($"/pages/new/{spaceId}")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync($"/pages/{otherPage}")).StatusCode);

        // Raw SQL has no filter, so the page's own row must be marked too.
        await using var scope = app.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<WikiDbContext>();
        Assert.Equal([id], await db.Nodes.IgnoreQueryFilters()
            .Where(node => node.DeletedAt != null).Select(node => node.Id).ToListAsync());
    }

    [Fact]
    public async Task Space_lists_only_its_own_pages_and_splits_a_long_list()
    {
        await CreatePageAsync("Elsewhere", "", await CreateSpaceAsync("Servers"));
        for (var number = 1; number <= PagedList.PageSize + 1; number++)
        {
            await CreatePageAsync($"Page {number:000}", "");
        }

        var first = await client.GetStringAsync($"/spaces/{spaceId}");
        var second = await client.GetStringAsync($"/spaces/{spaceId}?p=2");

        Assert.DoesNotContain("Elsewhere", first + second);
        Assert.Contains(">Page 050</a>", first);
        Assert.DoesNotContain(">Page 051</a>", first);
        Assert.Contains(">Page 051</a>", second);
    }

    [Fact]
    public async Task Post_without_antiforgery_token_is_refused()
    {
        var form = new FormUrlEncodedContent([KeyValuePair.Create("Form.Title", "Reset")]);

        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsync($"/pages/new/{spaceId}", form)).StatusCode);
        Assert.Empty(await GetRevisionsAsync());
    }

    [Theory]
    [InlineData("/js/editor.js")]
    [InlineData("/lib/tiptap/tiptap.js")]
    public async Task Editor_files_are_served(string address) =>
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync(address)).StatusCode);

    private async Task<long> CreateSpaceAsync(string name)
    {
        await using var scope = app.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<CreateSpaceHandler>()
            .HandleAsync(new CreateSpaceCommand(name, null), CancellationToken.None);
    }

    private async Task<long> CreatePageAsync(string title, string html, long? inSpace = null)
    {
        await using var scope = app.Services.CreateAsyncScope();
        var result = await scope.ServiceProvider.GetRequiredService<CreatePageHandler>()
            .HandleAsync(new CreatePageCommand(inSpace ?? spaceId, title, html), CancellationToken.None);
        return result.PageId;
    }

    private async Task<List<PageRevision>> GetRevisionsAsync()
    {
        await using var scope = app.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<WikiDbContext>()
            .PageRevisions.AsNoTracking().OrderBy(revision => revision.Id).ToListAsync();
    }
}
