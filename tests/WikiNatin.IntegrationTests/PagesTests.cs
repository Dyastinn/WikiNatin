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
    [InlineData("/pages/edit/999")]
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
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync($"/pages/edit/{id}")).StatusCode);
        Assert.Equal(EditPageResult.PageNotFound, await EditPageAsync(id, 1, "Reset"));
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync($"/pages/{otherPage}")).StatusCode);

        // Raw SQL has no filter, so the page's own row must be marked too.
        await using var scope = app.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<WikiDbContext>();
        Assert.Equal([id], await db.Nodes.IgnoreQueryFilters()
            .Where(node => node.DeletedAt != null).Select(node => node.Id).ToListAsync());
    }

    [Fact]
    public async Task Edit_form_starts_with_the_newest_text()
    {
        var id = await CreatePageAsync("Reset", "<p>One &amp; two</p>");
        await EditPageAsync(id, 1, "Restart", "<p>Three</p>");

        var form = await client.GetStringAsync($"/pages/edit/{id}");

        Assert.Contains("value=\"Restart\"", form);
        Assert.Contains("&lt;p&gt;Three&lt;/p&gt;</textarea>", form);
        Assert.Matches("name=\"RevisionNumber\"[^>]* value=\"2\"", form);
    }

    [Fact]
    public async Task Every_save_makes_a_revision_and_the_page_shows_the_newest()
    {
        var id = await CreatePageAsync("Reset", "<p>One</p>");
        await SubmitEditAsync(id, 1, "Reset", "<p>Two</p>");
        var response = await SubmitEditAsync(id, 2, " Restart ", "<h2>Three</h2><p>x</p>");

        var page = await response.Content.ReadAsStringAsync();
        var space = await client.GetStringAsync($"/spaces/{spaceId}");
        Assert.Contains("<h1>Restart</h1>", page);
        Assert.Contains("<h2>Three</h2><p>x</p>", page);
        Assert.Contains("/restart\">Restart</a>", space);
        Assert.DoesNotContain("Reset", space);
        Assert.Equal(
            [(1, "Reset", "One"), (2, "Reset", "Two"), (3, "Restart", "Three\nx")],
            (await GetRevisionsAsync()).Select(revision => (revision.Number, revision.Title, revision.PlainText)));
    }

    [Fact]
    public async Task Saving_over_someone_elses_save_is_stopped_once_and_keeps_the_text()
    {
        var id = await CreatePageAsync("Reset", "<p>One</p>");
        await SubmitEditAsync(id, 1, "Reset", "<p>Theirs</p>");

        var response = await SubmitEditAsync(id, 1, "My title", "<p>Mine</p>");

        var form = await response.Content.ReadAsStringAsync();
        Assert.Contains("Someone else saved this page", form);
        Assert.Contains("value=\"My title\"", form);
        Assert.Contains("&lt;p&gt;Mine&lt;/p&gt;</textarea>", form);
        Assert.Contains("<p>Theirs</p>", await client.GetStringAsync($"/pages/{id}"));

        // The form now carries the newest number, so a second save goes through and theirs stays as revision 2.
        Assert.Matches("name=\"RevisionNumber\"[^>]* value=\"2\"", form);
        await SubmitEditAsync(id, 2, "My title", "<p>Mine</p>");
        Assert.Equal(["One", "Theirs", "Mine"], (await GetRevisionsAsync()).Select(revision => revision.PlainText));
    }

    [Fact]
    public async Task Only_one_of_many_saves_at_the_same_moment_succeeds()
    {
        var id = await CreatePageAsync("Reset", "<p>One</p>");

        var results = await Task.WhenAll(
            Enumerable.Range(1, 10).Select(number => EditPageAsync(id, 1, $"Title {number}")));

        Assert.Single(results, EditPageResult.Saved);
        Assert.Equal(9, results.Count(result => result == EditPageResult.Conflict));
        var newest = (await GetRevisionsAsync())[^1];
        Assert.Equal(2, newest.Number);
        Assert.Contains($">{newest.Title}</a>", await client.GetStringAsync($"/spaces/{spaceId}"));
    }

    [Theory]
    [InlineData("", "", "1", "Enter a title.")]
    [InlineData("Deep", "<div>", "1", "nested too deeply")]
    [InlineData("Future", "", "99", "Someone else saved this page")]
    [InlineData("No number", "", "", "Kept text")]
    public async Task Bad_edit_is_refused_and_nothing_is_saved(
        string title, string repeated, string revisionNumber, string message)
    {
        var id = await CreatePageAsync("Reset", "<p>One</p>");
        var html = "<p>Kept text</p>" + string.Concat(Enumerable.Repeat(repeated, 200));

        var response = await client.SubmitFormAsync(
            $"/pages/edit/{id}", ("Form.Title", title), ("Form.Html", html), ("RevisionNumber", revisionNumber));

        var page = await response.Content.ReadAsStringAsync();
        Assert.Contains(message, page);
        Assert.Contains("Kept text", page);
        Assert.Single(await GetRevisionsAsync());
    }

    [Fact]
    public async Task Dangerous_html_is_removed_when_editing_too()
    {
        var id = await CreatePageAsync("Reset", "<p>One</p>");

        await SubmitEditAsync(id, 1, "Reset", "<p onclick=\"alert(1)\">Hi</p><script>alert(1)</script>");

        Assert.Equal("<p>Hi</p>", (await GetRevisionsAsync())[^1].Html);
    }

    [Fact]
    public async Task Edit_without_antiforgery_token_is_refused()
    {
        var id = await CreatePageAsync("Reset", "<p>One</p>");
        var form = new FormUrlEncodedContent(
            [KeyValuePair.Create("Form.Title", "Changed"), KeyValuePair.Create("RevisionNumber", "1")]);

        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsync($"/pages/edit/{id}", form)).StatusCode);
        Assert.Single(await GetRevisionsAsync());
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

    private Task<HttpResponseMessage> SubmitEditAsync(long id, int revisionNumber, string title, string html) =>
        client.SubmitFormAsync(
            $"/pages/edit/{id}",
            ("Form.Title", title), ("Form.Html", html), ("RevisionNumber", revisionNumber.ToString()));

    private async Task<EditPageResult> EditPageAsync(long id, int revisionNumber, string title, string html = "")
    {
        await using var scope = app.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<EditPageHandler>()
            .HandleAsync(new EditPageCommand(id, revisionNumber, title, html), CancellationToken.None);
    }

    private async Task<List<PageRevision>> GetRevisionsAsync()
    {
        await using var scope = app.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<WikiDbContext>()
            .PageRevisions.AsNoTracking().OrderBy(revision => revision.Id).ToListAsync();
    }
}
