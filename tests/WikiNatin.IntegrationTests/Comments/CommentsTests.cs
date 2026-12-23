using System.Net;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using WikiNatin.Data;
using WikiNatin.Web.Features.Permissions;

namespace WikiNatin.IntegrationTests.Comments;

// Cora has one role. The page is Reset, in the section Wi-Fi of the space Network.
public class CommentsTests(PostgresFixture postgres) : IClassFixture<PostgresFixture>, IAsyncLifetime
{
    private TestApp app = null!;
    private HttpClient admin = null!;
    private HttpClient cora = null!;
    private long role;
    private long space;
    private long wifi;
    private long reset;

    public async Task InitializeAsync()
    {
        app = await postgres.StartAppAsync();
        admin = app.CreateClient();
        cora = app.CreateSignedOutClient();
        cora.DefaultRequestHeaders.Add("Cookie", await app.CreateUserAsync("Cora"));
        role = await ReadAsync(async db =>
        {
            var added = new Role { Name = "IT" };
            db.Roles.Add(added);
            await db.SaveChangesAsync();
            var user = await db.Users.SingleAsync(user => user.Name == "Cora");
            db.UserRoles.Add(new IdentityUserRole<long> { UserId = user.Id, RoleId = added.Id });
            await db.SaveChangesAsync();
            return added.Id;
        });
        space = await app.CreateSpaceAsync("Network");
        wifi = await app.CreateSectionAsync(space, "Wi-Fi");
        reset = await app.CreatePageAsync(space, "Reset", wifi);
    }

    public async Task DisposeAsync() => await app.DisposeAsync();

    [Fact]
    public async Task Who_can_view_a_page_can_comment_and_others_see_it()
    {
        await app.GiveAsync(role, AccessPlace.ForSpace(space), AccessLevel.View);

        var added = await AddAsync(cora, reset, "  Gumana, salamat!  ");
        await AddAsync(admin, reset, "Second");

        Assert.Equal($"/pages/{reset}", added.RequestMessage!.RequestUri!.AbsolutePath);
        var html = await admin.GetStringAsync($"/pages/{reset}");
        Assert.Matches("(?s)Second.*Cora.*>Gumana, salamat!</p>", html); // The newest first.
    }

    [Fact]
    public async Task Text_is_shown_as_text()
    {
        await AddAsync(admin, reset, "<script>alert(1)</script>");

        var html = await admin.GetStringAsync($"/pages/{reset}");

        Assert.Contains("&lt;script&gt;alert(1)&lt;/script&gt;", html);
        Assert.DoesNotContain("<script>alert", html);
    }

    [Theory]
    [InlineData(" ", 0, "Write something first.")]
    [InlineData("a", 2001, "Use at most 2,000 characters.")]
    public async Task Bad_text_is_refused_and_kept_in_the_form(string text, int times, string error)
    {
        text = times == 0 ? text : new string(text[0], times);

        var refused = await AddAsync(admin, reset, text);

        var html = await refused.Content.ReadAsStringAsync();
        Assert.Contains(error, html);
        Assert.Contains(text, html);
        Assert.Equal(0, await ReadAsync(db => db.Comments.CountAsync()));
    }

    [Fact]
    public async Task Hidden_pages_missing_pages_and_sections_take_no_comments()
    {
        Assert.Equal(HttpStatusCode.NotFound, (await AddAsync(cora, reset, "Hi")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await cora.GetAsync($"/comments/new/{reset}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await AddAsync(admin, 999, "Hi")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await AddAsync(admin, wifi, "Hi")).StatusCode);
        Assert.Equal(0, await ReadAsync(db => db.Comments.CountAsync()));
    }

    [Fact]
    public async Task People_delete_their_own_and_managers_delete_all()
    {
        await app.GiveAsync(role, AccessPlace.ForSpace(space), AccessLevel.Edit);
        var own = await AddAndFindAsync(cora, "Mine");
        var other = await AddAndFindAsync(admin, "Theirs");
        var page = await cora.GetStringAsync($"/pages/{reset}");
        Assert.Contains($"/comments/delete/{own}\"", page);
        Assert.DoesNotContain($"/comments/delete/{other}\"", page);

        Assert.Equal(HttpStatusCode.Forbidden, (await cora.GetAsync($"/comments/delete/{other}")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await DeleteAsync(cora, other)).StatusCode);
        Assert.Contains("Mine", await cora.GetStringAsync($"/comments/delete/{own}"));
        await DeleteAsync(cora, own);
        Assert.Equal(["Theirs"], await ReadAsync(db => db.Comments.Select(comment => comment.Text).ToListAsync()));

        await app.GiveAsync(role, AccessPlace.ForSpace(space), AccessLevel.None);
        await app.GiveAsync(role, AccessPlace.ForSpace(space), AccessLevel.Manage);
        await DeleteAsync(cora, other);
        Assert.Equal(0, await ReadAsync(db => db.Comments.CountAsync()));
        Assert.Equal(2, await ReadAsync(db => db.Comments.IgnoreQueryFilters().CountAsync()));
    }

    [Fact]
    public async Task Comment_on_a_hidden_page_looks_like_it_does_not_exist()
    {
        await app.GiveAsync(role, AccessPlace.ForSpace(space), AccessLevel.View);
        var own = await AddAndFindAsync(cora, "Mine");
        await app.GiveAsync(role, AccessPlace.ForSpace(space), AccessLevel.None);

        foreach (var id in new[] { own, 999 })
        {
            Assert.Equal(HttpStatusCode.NotFound, (await cora.GetAsync($"/comments/delete/{id}")).StatusCode);
            Assert.Equal(HttpStatusCode.NotFound, (await DeleteAsync(cora, id)).StatusCode);
        }

        Assert.Equal(1, await ReadAsync(db => db.Comments.CountAsync()));
    }

    [Fact]
    public async Task Long_lists_are_split_into_pages()
    {
        await ReadAsync(async db =>
        {
            db.Comments.AddRange(Enumerable.Range(1, 51).Select(number => new Comment
            {
                NodeId = reset,
                AuthorId = app.AdminId,
                Text = $"Number {number}.",
                CreatedAt = DateTimeOffset.UtcNow,
            }));
            return await db.SaveChangesAsync();
        });

        var first = await admin.GetStringAsync($"/pages/{reset}");
        var second = await admin.GetStringAsync($"/pages/{reset}?c=2");

        Assert.Equal(50, Regex.Count(first, "Number \\d+\\."));
        Assert.Contains("Number 1.", second);
        Assert.Equal(1, Regex.Count(second, "Number \\d+\\."));
    }

    [Fact]
    public async Task Replies_are_under_their_comment_the_oldest_first()
    {
        await app.GiveAsync(role, AccessPlace.ForSpace(space), AccessLevel.View);
        var question = await AddAndFindAsync(admin, "Question one");
        await AddAsync(admin, reset, "Question two");

        var added = await AddAsync(cora, reset, "Answer a", question);
        await AddAsync(admin, reset, "Answer b", question);

        Assert.Contains("Your reply was added", await added.Content.ReadAsStringAsync());
        Assert.Matches("(?s)Question two</p>.*Question one</p>.*class=\"replies\".*Answer a</p>.*Answer b</p>",
            await cora.GetStringAsync($"/pages/{reset}"));
    }

    [Fact]
    public async Task Deleted_comment_stays_as_a_line_while_it_has_replies()
    {
        var question = await AddAndFindAsync(admin, "Secret question");
        await AddAsync(admin, reset, "Answer", question);
        await DeleteAsync(admin, question);

        var html = await admin.GetStringAsync($"/pages/{reset}");
        Assert.Contains("Comment deleted", html);
        Assert.Contains("Answer</p>", html);
        Assert.DoesNotContain("Secret question", html);

        // Someone who had the page open can still answer.
        await AddAsync(admin, reset, "Late", question);
        Assert.Contains("Late</p>", await admin.GetStringAsync($"/pages/{reset}"));

        foreach (var id in await ReadAsync(db => db.Comments.Select(comment => comment.Id).ToListAsync()))
        {
            await DeleteAsync(admin, id);
        }

        Assert.DoesNotContain("Comment deleted", await admin.GetStringAsync($"/pages/{reset}"));
    }

    [Fact]
    public async Task Replies_go_only_to_a_comment_on_the_same_page()
    {
        await app.GiveAsync(role, AccessPlace.ForNode(await app.CreatePageAsync(space, "Open")), AccessLevel.View);
        var open = await ReadAsync(db => db.Nodes.Where(node => node.Title == "Open").Select(node => node.Id).SingleAsync());
        var question = await AddAndFindAsync(admin, "Question");
        await AddAsync(admin, reset, "Answer", question);
        var answer = await ReadAsync(db => db.Comments.Where(comment => comment.Text == "Answer").Select(comment => comment.Id).SingleAsync());

        Assert.Equal(HttpStatusCode.NotFound, (await AddAsync(admin, reset, "Deeper", answer)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await AddAsync(admin, reset, "Missing", 999)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await AddAsync(cora, reset, "Hidden", question)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await AddAsync(cora, open, "Other page", question)).StatusCode);
        Assert.Equal(2, await ReadAsync(db => db.Comments.CountAsync()));
    }

    [Fact]
    public async Task Comment_takes_a_limited_number_of_replies()
    {
        var question = await AddAndFindAsync(admin, "Question");
        await ReadAsync(async db =>
        {
            db.Comments.AddRange(Enumerable.Range(1, 100).Select(number => new Comment
            {
                NodeId = reset,
                ReplyToId = question,
                AuthorId = app.AdminId,
                Text = $"Number {number}.",
                CreatedAt = DateTimeOffset.UtcNow,
            }));
            return await db.SaveChangesAsync();
        });

        Assert.DoesNotContain($"reply={question}", await admin.GetStringAsync($"/pages/{reset}"));
        Assert.Equal(HttpStatusCode.NotFound, (await AddAsync(admin, reset, "One more", question)).StatusCode);
    }

    [Fact]
    public async Task Refused_reply_is_kept_and_is_still_a_reply()
    {
        var question = await AddAndFindAsync(admin, "Question");
        var text = new string('a', 2001);

        var refused = await (await AddAsync(admin, reset, text, question)).Content.ReadAsStringAsync();

        Assert.Contains("Use at most 2,000 characters.", refused);
        Assert.Contains(text, refused);
        Assert.Contains("Add reply", refused);
    }

    private static async Task<HttpResponseMessage> AddAsync(HttpClient browser, long page, string text, long? replyTo = null) =>
        await browser.PostAsync($"/comments/new/{page}{(replyTo is null ? "" : $"?reply={replyTo}")}", new FormUrlEncodedContent(
            await browser.AddTokenAsync("/account", [("Form.Text", text)])));

    private static async Task<HttpResponseMessage> DeleteAsync(HttpClient browser, long comment) =>
        await browser.PostAsync($"/comments/delete/{comment}", new FormUrlEncodedContent(
            await browser.AddTokenAsync("/account", [])));

    private async Task<long> AddAndFindAsync(HttpClient browser, string text)
    {
        await AddAsync(browser, reset, text);
        return await ReadAsync(db => db.Comments.Where(comment => comment.Text == text).Select(comment => comment.Id).SingleAsync());
    }

    private async Task<T> ReadAsync<T>(Func<WikiDbContext, Task<T>> read)
    {
        await using var scope = app.Services.CreateAsyncScope();
        return await read(scope.ServiceProvider.GetRequiredService<WikiDbContext>());
    }
}
