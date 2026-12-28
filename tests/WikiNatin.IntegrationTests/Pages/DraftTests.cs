using System.Net;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using WikiNatin.Data;
using WikiNatin.Web.Features.Pages;

namespace WikiNatin.IntegrationTests.Pages;

public class DraftTests(PostgresFixture postgres) : IClassFixture<PostgresFixture>, IAsyncLifetime
{
    private TestApp app = null!;
    private HttpClient client = null!;
    private HttpClient cora = null!;
    private long space;
    private long page;

    public async Task InitializeAsync()
    {
        app = await postgres.StartAppAsync();
        client = app.CreateClient();
        cora = app.CreateSignedOutClient();
        cora.DefaultRequestHeaders.Add("Cookie", await app.CreateUserAsync("Cora", allSpaces: AccessLevel.Manage));
        space = await app.CreateSpaceAsync("Network");
        page = await app.CreatePageAsync(space, "Reset");
    }

    public async Task DisposeAsync() => await app.DisposeAsync();

    private string Edit => $"/pages/edit/{page}";

    private string New => $"/pages/new/{space}";

    [Fact]
    public async Task Draft_of_a_page_comes_back_only_for_its_writer_and_changes_nothing_else()
    {
        Assert.Equal(HttpStatusCode.NoContent, (await SaveDraftAsync(client, Edit, "Half", "<p>Written so far</p>")).StatusCode);
        await SaveDraftAsync(client, Edit, "Half done", "<p>Written further</p>");

        var mine = await client.GetStringAsync(Edit);
        Assert.Contains("value=\"Half done\"", mine);
        Assert.Contains("Written further", mine);
        Assert.Contains("Delete draft", mine);

        var hers = await cora.GetStringAsync(Edit);
        Assert.Contains("value=\"Reset\"", hers);
        Assert.DoesNotContain("Written", hers);
        Assert.DoesNotContain("Delete draft", hers);

        Assert.DoesNotContain("Written", await client.GetStringAsync($"/pages/{page}"));
        Assert.Equal(1, await ReadAsync(db => db.PageRevisions.CountAsync()));
        Assert.Equal(1, await ReadAsync(db => db.PageDrafts.CountAsync()));
    }

    [Fact]
    public async Task Draft_of_a_new_page_comes_back_in_the_same_place()
    {
        var section = await app.CreateSectionAsync(space, "Wi-Fi");
        var inSection = $"{New}?section={section}";
        await SaveDraftAsync(client, New, "", "<p>At the top</p>");
        await SaveDraftAsync(client, inSection, "Inside", "<p>In the section</p>");

        Assert.Contains("At the top", await client.GetStringAsync(New));
        Assert.Contains("In the section", await client.GetStringAsync(inSection));
        Assert.DoesNotContain("At the top", await cora.GetStringAsync(New));
        Assert.Equal(1, await ReadAsync(db => db.Nodes.CountAsync(node => node.Kind == NodeKind.Page)));

        await client.SubmitFormAsync(inSection, ("Form.Title", "Inside"));
        Assert.DoesNotContain("In the section", await client.GetStringAsync(inSection));
        Assert.Contains("At the top", await client.GetStringAsync(New));
    }

    [Fact]
    public async Task Saving_the_page_deletes_only_your_own_draft()
    {
        await SaveDraftAsync(client, Edit, "Mine", "");
        await SaveDraftAsync(cora, Edit, "Hers", "");

        await client.SubmitFormAsync(Edit, ("Form.Title", "Mine"), ("RevisionNumber", "1"));

        Assert.DoesNotContain("Delete draft", await client.GetStringAsync(Edit));
        Assert.Contains("value=\"Hers\"", await cora.GetStringAsync(Edit));
    }

    [Fact]
    public async Task Draft_can_be_deleted_without_saving()
    {
        await SaveDraftAsync(client, Edit, "Mine", "");
        await SaveDraftAsync(client, New, "New one", "");
        await SaveDraftAsync(cora, Edit, "Hers", "");

        await PostAsync(client, Edit, "DeleteDraft");
        var response = await PostAsync(client, New, "DeleteDraft");

        Assert.Contains("Draft deleted", await response.Content.ReadAsStringAsync());
        Assert.Contains("value=\"Reset\"", await client.GetStringAsync(Edit));
        Assert.DoesNotContain("New one", await client.GetStringAsync(New));
        Assert.Contains("value=\"Hers\"", await cora.GetStringAsync(Edit));
    }

    [Fact]
    public async Task Draft_older_than_the_page_warns_every_time_until_it_is_saved()
    {
        await SaveDraftAsync(client, Edit, "Mine", "<p>My text</p>");
        await cora.SubmitFormAsync(Edit, ("Form.Title", "Hers"), ("RevisionNumber", "1"));

        for (var time = 0; time < 2; time++)
        {
            var html = await client.GetStringAsync(Edit);
            Assert.Contains("Someone else saved this page", html);
            Assert.Contains("My text", html);
            Assert.Contains("name=\"RevisionNumber\" value=\"2\"", html);

            // Writing on doesn't hide the warning next time.
            await SaveDraftAsync(client, Edit, "Mine", "<p>My text</p>", revision: 2);
        }

        await client.SubmitFormAsync(Edit, ("Form.Title", "Mine"), ("RevisionNumber", "2"));
        Assert.Contains("Mine</h1>", await client.GetStringAsync($"/pages/{page}"));
        Assert.DoesNotContain("Someone else", await client.GetStringAsync(Edit));
    }

    [Fact]
    public async Task Refused_save_keeps_the_draft()
    {
        await SaveDraftAsync(client, Edit, "Mine", "<p>My text</p>");
        await cora.SubmitFormAsync(Edit, ("Form.Title", "Hers"), ("RevisionNumber", "1"));

        await client.SubmitFormAsync(Edit, ("Form.Title", ""), ("RevisionNumber", "1"));
        await client.SubmitFormAsync(Edit, ("Form.Title", "Mine"), ("RevisionNumber", "1"));

        Assert.Contains("My text", await client.GetStringAsync(Edit));
    }

    [Fact]
    public async Task Unsafe_html_is_removed_from_a_draft()
    {
        await SaveDraftAsync(client, Edit, "Mine", "<p onclick=\"steal()\">Hi</p><script>steal()</script>");

        Assert.Equal("<p>Hi</p>", await ReadAsync(db => db.PageDrafts.Select(draft => draft.Html).SingleAsync()));
    }

    [Fact]
    public async Task Bad_drafts_are_refused()
    {
        var deep = string.Concat(Enumerable.Repeat("<blockquote>", 200));
        Assert.Equal(HttpStatusCode.BadRequest, (await SaveDraftAsync(client, Edit, new string('a', 201), "")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await SaveDraftAsync(client, New, new string('a', 201), "")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await SaveDraftAsync(client, Edit, "a\0b", "")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await SaveDraftAsync(client, Edit, "Deep", deep)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await SaveDraftAsync(client, New, "Long", new string('a', 500_001))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest,
            (await client.PostAsync($"{Edit}?handler=Draft", new FormUrlEncodedContent([]))).StatusCode);

        Assert.Equal(0, await ReadAsync(db => db.PageDrafts.CountAsync()));
    }

    [Fact]
    public async Task Places_that_do_not_exist_get_no_draft()
    {
        var section = await app.CreateSectionAsync(space, "Wi-Fi");
        var otherSpace = await app.CreateSpaceAsync("Other");

        foreach (var address in new[]
        {
            "/pages/edit/999", $"/pages/edit/{section}", "/pages/new/999",
            $"{New}?section=999", $"{New}?section={page}", $"/pages/new/{otherSpace}?section={section}",
        })
        {
            Assert.Equal((address, HttpStatusCode.NotFound),
                (address, (await SaveDraftAsync(client, address, "Mine", "")).StatusCode));
        }

        Assert.Equal(0, await ReadAsync(db => db.PageDrafts.CountAsync()));
    }

    [Fact]
    public async Task First_drafts_from_two_tabs_at_the_same_moment_make_one()
    {
        var user = await ReadAsync(db => db.Users.Select(item => item.Id).FirstAsync());

        await Task.WhenAll(Enumerable.Range(1, 5).Select(async tab =>
        {
            await using var scope = app.Services.CreateAsyncScope();
            Assert.Equal(SaveDraftResult.Saved, await scope.ServiceProvider.GetRequiredService<SaveDraftHandler>().HandleAsync(
                new SaveDraftCommand(user, DraftPlace.ForNewPage(space, null), 0, $"Tab {tab}", "", [], []), CancellationToken.None));
        }));

        Assert.Equal(1, await ReadAsync(db => db.PageDrafts.CountAsync()));
    }

    private Task<HttpResponseMessage> SaveDraftAsync(
        HttpClient browser, string address, string title, string html, int revision = 1) =>
        PostAsync(browser, address, "Draft", ("Form.Title", title), ("Form.Html", html), ("RevisionNumber", $"{revision}"));

    // With the token of a page that always exists.
    private async Task<HttpResponseMessage> PostAsync(
        HttpClient browser, string address, string handler, params (string Name, string Value)[] fields)
    {
        var form = await browser.AddTokenAsync(New, fields);
        return await browser.PostAsync(
            $"{address}{(address.Contains('?') ? '&' : '?')}handler={handler}", new FormUrlEncodedContent(form));
    }

    private async Task<TResult> ReadAsync<TResult>(Func<WikiDbContext, Task<TResult>> read)
    {
        await using var scope = app.Services.CreateAsyncScope();
        return await read(scope.ServiceProvider.GetRequiredService<WikiDbContext>());
    }
}
