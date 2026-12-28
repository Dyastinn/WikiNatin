using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using WikiNatin.Data;

namespace WikiNatin.IntegrationTests.Pages;

public class AuthorshipTests(PostgresFixture postgres) : IClassFixture<PostgresFixture>, IAsyncLifetime
{
    private TestApp app = null!;
    private HttpClient client = null!;
    private HttpClient cora = null!;

    public async Task InitializeAsync()
    {
        app = await postgres.StartAppAsync();
        client = app.CreateClient();
        cora = app.CreateSignedOutClient();
        cora.DefaultRequestHeaders.Add("Cookie", await app.CreateUserAsync("Cora <b>", allSpaces: AccessLevel.Manage, canCreateSpaces: true));
    }

    public async Task DisposeAsync() => await app.DisposeAsync();

    [Fact]
    public async Task New_content_remembers_who_made_it()
    {
        await cora.SubmitFormAsync("/spaces/new", ("Form.Name", "Network"));
        var space = await ReadAsync(db => db.Spaces.SingleAsync());
        await cora.SubmitFormAsync($"/sections/new/{space.Id}", ("Form.Name", "Wi-Fi"));
        await cora.SubmitFormAsync($"/pages/new/{space.Id}", ("Form.Title", "Reset"));

        var id = await ReadAsync(db => db.Users.Where(user => user.Name == "Cora <b>").Select(user => user.Id).SingleAsync());
        Assert.Equal(id, space.CreatedById);
        Assert.Equal([id, id], await ReadAsync(db => db.Nodes.Select(node => node.CreatedById).ToListAsync()));
        Assert.Equal(id, await ReadAsync(db => db.PageRevisions.Select(revision => revision.AuthorId).SingleAsync()));
    }

    [Fact]
    public async Task Page_history_and_space_card_show_who_saved_last()
    {
        var page = await app.CreatePageAsync(await app.CreateSpaceAsync("Network"), "Reset");
        await app.ForgetAuthorsAsync();
        await SaveAsync(client, page, 1);
        await SaveAsync(cora, page, 2);

        Assert.Contains("Last edited by Cora &lt;b&gt;", await client.GetStringAsync($"/pages/{page}"));
        Assert.Matches("(?s)Saved by Cora &lt;b&gt;.*Saved by Test user.*Saved by Unknown",
            await client.GetStringAsync($"/pages/history/{page}"));
        var home = await client.GetStringAsync("/spaces");
        Assert.Contains("Cora &lt;b&gt;", home);
        Assert.Matches("class=\"avatar cover-[1-8]\"[^>]*>C<", home);

        // Bringing back a version is a save too.
        await client.SubmitFormAsync($"/pages/history/{page}/1", ("NewestNumber", "3"));
        Assert.Contains("Last edited by Test user", await client.GetStringAsync($"/pages/{page}"));
    }

    [Fact]
    public async Task Author_cannot_be_chosen_in_the_form()
    {
        var page = await app.CreatePageAsync(await app.CreateSpaceAsync("Network"), "Reset");

        await cora.SubmitFormAsync($"/pages/edit/{page}", ("Form.Title", "Reset"), ("RevisionNumber", "1"),
            ("UserId", "1"), ("AuthorId", "1"), ("Form.UserId", "1"));

        Assert.Contains("Last edited by Cora", await client.GetStringAsync($"/pages/{page}"));
    }

    [Fact]
    public async Task Content_from_before_accounts_shows_unknown()
    {
        var page = await app.CreatePageAsync(await app.CreateSpaceAsync("Network"), "Reset");
        await app.ForgetAuthorsAsync();

        var html = await client.GetStringAsync($"/pages/{page}");

        Assert.Contains("Last edited by Unknown", html);
        Assert.Single(Regex.Matches(html, "class=\"avatar")); // Only in the account menu.
        Assert.Single(Regex.Matches(await client.GetStringAsync("/spaces"), "class=\"avatar"));
    }

    [Fact]
    public async Task Disabled_people_keep_their_name_on_what_they_wrote()
    {
        var page = await app.CreatePageAsync(await app.CreateSpaceAsync("Network"), "Reset");
        await app.ForgetAuthorsAsync();
        await SaveAsync(cora, page, 1);

        await ReadAsync(db => db.Users.Where(user => user.Name == "Cora <b>")
            .ExecuteUpdateAsync(set => set.SetProperty(user => user.DisabledAt, DateTimeOffset.UtcNow)));

        Assert.Contains("Last edited by Cora", await client.GetStringAsync($"/pages/{page}"));
    }

    private static Task<HttpResponseMessage> SaveAsync(HttpClient browser, long page, int revision) =>
        browser.SubmitFormAsync($"/pages/edit/{page}", ("Form.Title", "Reset"), ("RevisionNumber", $"{revision}"));

    private async Task<TResult> ReadAsync<TResult>(Func<WikiDbContext, Task<TResult>> read)
    {
        await using var scope = app.Services.CreateAsyncScope();
        return await read(scope.ServiceProvider.GetRequiredService<WikiDbContext>());
    }
}
