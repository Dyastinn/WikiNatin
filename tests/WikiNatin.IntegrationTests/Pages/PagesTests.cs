using System.Net;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using WikiNatin.Data;
using WikiNatin.Web.Features.Pages;
using WikiNatin.Web.Features.Permissions;
using WikiNatin.Web.Features.Shared;
using WikiNatin.Web.Features.Spaces;

namespace WikiNatin.IntegrationTests.Pages;

public class PagesTests(PostgresFixture postgres) : IClassFixture<PostgresFixture>, IAsyncLifetime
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
        Assert.Contains(">Reset the router</h1>", page);
        Assert.Contains("<h2 id=\"h-steps\">Steps</h2><p>Unplug it.</p>", page);
        Assert.Contains("Last edited by Test user", page);
        Assert.Contains(">Network</a>", page);
        Assert.Matches("/reset-the-router\">.*Reset the router</a>", space);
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
    public async Task Page_with_two_headings_lists_them_as_text_and_links()
    {
        var address = $"/pages/new/{spaceId}";
        var one = await client.SubmitFormAsync(address, ("Form.Title", "One"), ("Form.Html", "<h2>Start</h2><p>a</p>"));
        var two = await client.SubmitFormAsync(
            address, ("Form.Title", "Two"), ("Form.Html", "<h2>Start</h2><p>a</p><h3>Use &lt;b&gt; &amp; i</h3>"));

        Assert.DoesNotContain("On this page", await one.Content.ReadAsStringAsync());
        var html = await two.Content.ReadAsStringAsync();
        Assert.Contains("On this page", html);
        Assert.Contains("<a href=\"#h-start\">Start</a>", html);
        Assert.Contains("<a href=\"#h-use-b-i\">Use &lt;b&gt; &amp; i</a>", html);
        Assert.Contains("<h3 id=\"h-use-b-i\">Use &lt;b&gt; &amp; i</h3>", html);
    }

    [Fact]
    public async Task Page_opens_with_a_wrong_slug()
    {
        var id = await CreatePageAsync("Reset", "<p>Hi</p>");

        Assert.Contains(">Reset</h1>", await client.GetStringAsync($"/pages/{id}/something-else"));
    }

    [Theory]
    [InlineData("/pages/999")]
    [InlineData("/pages/new/999")]
    [InlineData("/pages/edit/999")]
    [InlineData("/pages/history/999")]
    [InlineData("/pages/delete/999")]
    [InlineData("/pages/history/999/1")]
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
        await Assert.ThrowsAsync<NoAccessException>(() => EditPageAsync(id, 1, "Reset"));
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync($"/pages/history/{id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync($"/pages/history/{id}/1")).StatusCode);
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
        Assert.Contains(">Restart</h1>", page);
        Assert.Contains("<h2 id=\"h-three\">Three</h2><p>x</p>", page);
        Assert.Matches("/restart\">.*Restart</a>", space);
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
    public async Task History_lists_every_version_newest_first_and_marks_the_current_one()
    {
        var id = await CreateEditedPageAsync(3);
        await app.ForgetAuthorsAsync();

        var history = await client.GetStringAsync($"/pages/history/{id}");

        Assert.Matches("(?s)Version 3.*Current.*Title 3.*Version 2.*Title 2.*Version 1.*Title 1", history);
        Assert.Single(Regex.Matches(history, "class=\"badge\""));
        Assert.Contains("Saved by Unknown", history);
    }

    [Fact]
    public async Task Long_history_is_split()
    {
        var id = await CreateEditedPageAsync(PagedList.PageSize + 1);

        Assert.DoesNotContain("Title 1<", await client.GetStringAsync($"/pages/history/{id}"));
        Assert.Contains("Title 1<", await client.GetStringAsync($"/pages/history/{id}?p=2"));
    }

    [Fact]
    public async Task Old_version_can_be_read_and_the_newest_opens_the_page_itself()
    {
        var id = await CreateEditedPageAsync(2);

        var old = await client.GetStringAsync($"/pages/history/{id}/1");
        var newest = await client.GetAsync($"/pages/history/{id}/2");

        Assert.Contains(">Title 1</h1>", old);
        Assert.Contains("<p>Text 1</p>", old);
        Assert.Equal($"/pages/{id}", newest.RequestMessage!.RequestUri!.AbsolutePath);
    }

    [Fact]
    public async Task Restoring_revision_2_of_5_creates_revision_6_and_keeps_the_rest()
    {
        var id = await CreateEditedPageAsync(5);

        var response = await client.SubmitFormAsync($"/pages/history/{id}/2", ("NewestNumber", "5"));

        var page = await response.Content.ReadAsStringAsync();
        Assert.Contains(">Title 2</h1>", page);
        Assert.Contains("<p>Text 2</p>", page);
        Assert.Contains("Title 2</a>", await client.GetStringAsync($"/spaces/{spaceId}"));
        Assert.Equal(
            [(1, "Text 1"), (2, "Text 2"), (3, "Text 3"), (4, "Text 4"), (5, "Text 5"), (6, "Text 2")],
            (await GetRevisionsAsync()).Select(revision => (revision.Number, revision.PlainText)));
    }

    [Fact]
    public async Task Restoring_over_someone_elses_save_is_stopped_once()
    {
        var id = await CreateEditedPageAsync(3);

        var response = await client.SubmitFormAsync($"/pages/history/{id}/1", ("NewestNumber", "2"));

        var page = await response.Content.ReadAsStringAsync();
        Assert.Contains("Nothing was restored yet", page);
        Assert.Matches("name=\"NewestNumber\"[^>]* value=\"3\"", page);
        Assert.Equal(3, (await GetRevisionsAsync()).Count);
    }

    [Fact]
    public async Task Version_of_another_page_returns_404_and_cannot_be_restored()
    {
        var id = await CreateEditedPageAsync(2);
        var other = await CreatePageAsync("Other", "<p>Other</p>");

        await using var scope = app.Services.CreateAsyncScope();
        var restored = await scope.ServiceProvider.GetRequiredService<RestoreRevisionHandler>()
            .HandleAsync(new RestoreRevisionCommand(other, 2, 1, app.AdminId), CancellationToken.None);

        Assert.Equal(EditPageResult.PageNotFound, restored);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync($"/pages/history/{other}/2")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync($"/pages/history/{id}/1")).StatusCode);
    }

    [Fact]
    public async Task Restore_without_antiforgery_token_is_refused()
    {
        var id = await CreateEditedPageAsync(2);
        var form = new FormUrlEncodedContent([KeyValuePair.Create("NewestNumber", "2")]);

        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsync($"/pages/history/{id}/1", form)).StatusCode);
        Assert.Equal(2, (await GetRevisionsAsync()).Count);
    }

    [Fact]
    public async Task Delete_asks_first_and_changes_nothing()
    {
        var id = await CreatePageAsync("<b>Reset</b>", "<p>Hi</p>");

        var question = await client.GetStringAsync($"/pages/delete/{id}");

        Assert.Contains("&lt;b&gt;Reset&lt;/b&gt;", question);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync($"/pages/{id}")).StatusCode);
    }

    [Fact]
    public async Task Deleted_page_is_gone_everywhere_but_kept_in_the_database()
    {
        var id = await CreateEditedPageAsync(2);
        var other = await CreatePageAsync("Other", "<p>Hi</p>");

        var response = await client.SubmitFormAsync($"/pages/delete/{id}");

        var space = await response.Content.ReadAsStringAsync();
        Assert.Equal($"/spaces/{spaceId}", response.RequestMessage!.RequestUri!.AbsolutePath);
        Assert.DoesNotContain("Title 2", space);
        Assert.Contains("Other</a>", space);
        foreach (var address in new[] { $"/pages/{id}", $"/pages/edit/{id}", $"/pages/delete/{id}", $"/pages/history/{id}", $"/pages/history/{id}/1" })
        {
            Assert.Equal((address, HttpStatusCode.NotFound), (address, (await client.GetAsync(address)).StatusCode));
        }

        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync($"/pages/{other}")).StatusCode);
        await using var scope = app.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<WikiDbContext>();
        Assert.Equal(2, await db.PageRevisions.IgnoreQueryFilters().CountAsync(revision => revision.NodeId == id));
    }

    [Fact]
    public async Task Deleted_page_cannot_be_changed_restored_or_deleted_again()
    {
        var id = await CreateEditedPageAsync(2);
        await client.SubmitFormAsync($"/pages/delete/{id}");

        await using var scope = app.Services.CreateAsyncScope();
        var services = scope.ServiceProvider;
        await Assert.ThrowsAsync<NoAccessException>(() => services.GetRequiredService<DeletePageHandler>()
            .HandleAsync(new DeletePageCommand(id, app.AdminId), CancellationToken.None));
        Assert.Equal(EditPageResult.PageNotFound, await services.GetRequiredService<RestoreRevisionHandler>()
            .HandleAsync(new RestoreRevisionCommand(id, 1, 2, app.AdminId), CancellationToken.None));
        await Assert.ThrowsAsync<NoAccessException>(() => EditPageAsync(id, 2, "Changed"));
    }

    [Fact]
    public async Task Delete_without_antiforgery_token_is_refused()
    {
        var id = await CreatePageAsync("Reset", "<p>Hi</p>");

        var response = await client.PostAsync($"/pages/delete/{id}", new FormUrlEncodedContent([]));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync($"/pages/{id}")).StatusCode);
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
        Assert.Contains(">Page 050</span>", first);
        Assert.DoesNotContain(">Page 051</span>", first);
        Assert.Contains(">Page 051</span>", second);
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

    private Task<long> CreateSpaceAsync(string name) => app.CreateSpaceAsync(name);

    private async Task<long> CreatePageAsync(string title, string html, long? inSpace = null)
    {
        await using var scope = app.Services.CreateAsyncScope();
        var result = await scope.ServiceProvider.GetRequiredService<CreatePageHandler>()
            .HandleAsync(new CreatePageCommand(inSpace ?? spaceId, title, html, app.AdminId), CancellationToken.None);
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
            .HandleAsync(new EditPageCommand(id, revisionNumber, title, html, app.AdminId), CancellationToken.None);
    }

    // A page saved this many times: "Title 1" with "Text 1", then "Title 2" with "Text 2"...
    private async Task<long> CreateEditedPageAsync(int revisions)
    {
        var id = await CreatePageAsync("Title 1", "<p>Text 1</p>");
        for (var number = 2; number <= revisions; number++)
        {
            await EditPageAsync(id, number - 1, $"Title {number}", $"<p>Text {number}</p>");
        }

        return id;
    }

    private async Task<List<PageRevision>> GetRevisionsAsync()
    {
        await using var scope = app.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<WikiDbContext>()
            .PageRevisions.AsNoTracking().OrderBy(revision => revision.Id).ToListAsync();
    }
}
