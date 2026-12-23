using System.Net;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using WikiNatin.Data;
using WikiNatin.Web.Features.Permissions;
using WikiNatin.Web.Features.Shortcuts;

namespace WikiNatin.IntegrationTests.Shortcuts;

// Favorites and recently viewed pages on the home page. Cora has one role.
//
//   Network
//     Wi-Fi      section
//       Reset    page
//     Router     page
public class ShortcutsTests(PostgresFixture postgres) : IClassFixture<PostgresFixture>, IAsyncLifetime
{
    private TestApp app = null!;
    private HttpClient admin = null!;
    private HttpClient cora = null!;
    private long role;
    private long space;
    private long wifi;
    private long reset;
    private long router;

    public async Task InitializeAsync()
    {
        app = await postgres.StartAppAsync();
        admin = app.CreateClient();
        cora = app.CreateSignedOutClient();
        cora.DefaultRequestHeaders.Add("Cookie", await app.CreateUserAsync("Cora"));
        await using var scope = app.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<WikiDbContext>();
        var added = new Role { Name = "IT" };
        db.Roles.Add(added);
        await db.SaveChangesAsync();
        role = added.Id;
        var user = await db.Users.SingleAsync(user => user.Name == "Cora");
        db.UserRoles.Add(new IdentityUserRole<long> { UserId = user.Id, RoleId = role });
        await db.SaveChangesAsync();

        space = await app.CreateSpaceAsync("Network");
        wifi = await app.CreateSectionAsync(space, "Wi-Fi");
        reset = await app.CreatePageAsync(space, "Reset", wifi);
        router = await app.CreatePageAsync(space, "Router");
    }

    public async Task DisposeAsync() => await app.DisposeAsync();

    [Fact]
    public async Task Home_has_no_empty_lists()
    {
        var home = await admin.GetStringAsync("/");

        Assert.DoesNotContain("Favorites", home);
        Assert.DoesNotContain("Recently viewed", home);
        Assert.Contains("the pages you open will be here", home);
    }

    [Fact]
    public async Task Lists_are_only_on_home_and_spaces_only_on_their_own_page()
    {
        await SetAsync(admin, reset, true); // Also opens the page.

        var home = await admin.GetStringAsync("/");
        var spaces = await admin.GetStringAsync("/spaces");

        Assert.Contains("Reset", home);
        Assert.DoesNotContain("class=\"card\"", home);
        Assert.Contains(">Network</a>", spaces);
        Assert.DoesNotContain("Reset", spaces);
        Assert.DoesNotContain("Recently viewed", spaces);
    }

    [Fact]
    public async Task Sections_and_pages_become_favorites_by_name_with_their_place()
    {
        Assert.Contains("Add to favorites", await admin.GetStringAsync($"/pages/{reset}"));
        var saved = await SetAsync(admin, reset, true);
        await SetAsync(admin, wifi, true);
        await SetAsync(admin, reset, true); // Twice changes nothing.

        Assert.StartsWith($"/pages/{reset}/", saved.RequestMessage!.RequestUri!.AbsolutePath);
        var html = await saved.Content.ReadAsStringAsync();
        Assert.Contains("Added to your favorites.", html);
        Assert.Contains("Remove from favorites", html);
        var favorites = await ReadListAsync(admin, "Favorites");
        Assert.Equal(["Reset", "Wi-Fi"], favorites.Titles);
        Assert.Contains("Network › Wi-Fi", favorites.Html);
    }

    [Fact]
    public async Task Favorite_can_be_removed()
    {
        await SetAsync(admin, wifi, true);
        var removed = await SetAsync(admin, wifi, false);

        Assert.StartsWith($"/sections/{wifi}/", removed.RequestMessage!.RequestUri!.AbsolutePath);
        Assert.Contains("Add to favorites", await removed.Content.ReadAsStringAsync());
        Assert.DoesNotContain("Favorites", await admin.GetStringAsync("/"));
    }

    [Fact]
    public async Task Opened_pages_are_listed_newest_first_and_once()
    {
        foreach (var page in new[] { reset, router, reset })
        {
            await admin.GetStringAsync($"/pages/{page}");
        }

        Assert.Equal(["Reset", "Router"], (await ReadListAsync(admin, "Recently viewed")).Titles);
    }

    [Fact]
    public async Task Shortcuts_are_only_for_the_person_who_made_them()
    {
        await app.GiveAsync(role, AccessPlace.ForSpace(space), AccessLevel.View);
        await SetAsync(admin, router, true);
        await admin.GetStringAsync($"/pages/{reset}");

        var home = await cora.GetStringAsync("/");

        Assert.DoesNotContain("Router", home);
        Assert.DoesNotContain("Reset", home);
        Assert.Contains("Add to favorites", await cora.GetStringAsync($"/pages/{router}"));
    }

    [Fact]
    public async Task What_someone_cannot_open_anymore_is_left_out()
    {
        await app.GiveAsync(role, AccessPlace.ForSpace(space), AccessLevel.View);
        await SetAsync(cora, reset, true); // Also opens the page.
        Assert.Equal(2, Regex.Count(await cora.GetStringAsync("/"), ">Reset<"));

        await app.GiveAsync(role, AccessPlace.ForSpace(space), AccessLevel.None);
        Assert.DoesNotContain("Reset", await cora.GetStringAsync("/"));

        await app.GiveAsync(role, AccessPlace.ForSpace(space), AccessLevel.View);
        Assert.Contains("Reset", await cora.GetStringAsync("/"));
        await admin.SubmitFormAsync($"/pages/delete/{reset}");
        Assert.DoesNotContain("Reset", await cora.GetStringAsync("/"));
    }

    [Fact]
    public async Task Hidden_and_missing_items_cannot_become_favorites()
    {
        foreach (var id in new[] { reset, 999 })
        {
            Assert.Equal(HttpStatusCode.NotFound, (await SetAsync(cora, id, true)).StatusCode);
        }

        Assert.Equal(HttpStatusCode.NotFound, (await admin.GetAsync($"/favorites/{reset}")).StatusCode);
        Assert.Equal(0, await CountAsync(db => db.Favorites.CountAsync()));
    }

    [Fact]
    public async Task Hidden_page_is_not_recorded_as_viewed()
    {
        await cora.GetAsync($"/pages/{reset}");

        Assert.Equal(0, await CountAsync(db => db.PageViews.CountAsync()));
    }

    [Fact]
    public async Task Only_the_newest_views_are_kept_and_a_few_shown()
    {
        var pages = new List<long>();
        for (var number = 1; number <= 52; number++)
        {
            pages.Add(await app.CreatePageAsync(space, $"Page {number}"));
        }

        await using (var scope = app.Services.CreateAsyncScope())
        {
            var record = scope.ServiceProvider.GetRequiredService<RecordViewHandler>();
            foreach (var page in pages)
            {
                await record.HandleAsync(new RecordViewCommand(app.AdminId, page), CancellationToken.None);
            }
        }

        Assert.Equal(50, await CountAsync(db => db.PageViews.CountAsync()));
        Assert.Equal(0, await CountAsync(db => db.PageViews.CountAsync(view => view.NodeId == pages[0])));
        Assert.Equal(
            Enumerable.Range(45, 8).Reverse().Select(number => $"Page {number}"),
            (await ReadListAsync(admin, "Recently viewed")).Titles);
    }

    private static async Task<HttpResponseMessage> SetAsync(HttpClient browser, long id, bool isFavorite) =>
        await browser.PostAsync($"/favorites/{id}", new FormUrlEncodedContent(
            await browser.AddTokenAsync("/account", [("IsFavorite", isFavorite ? "true" : "false")])));

    // The names in one list of the home page.
    private static async Task<(string Html, IEnumerable<string> Titles)> ReadListAsync(HttpClient browser, string heading)
    {
        var html = WebUtility.HtmlDecode(await browser.GetStringAsync("/"));
        var list = Regex.Match(html, $"(?s)<h2>{heading}</h2>.*?</section>").Value;
        return (list, Regex.Matches(list, "class=\"row-title\">([^<]+)<").Select(match => match.Groups[1].Value));
    }

    private async Task<int> CountAsync(Func<WikiDbContext, Task<int>> count)
    {
        await using var scope = app.Services.CreateAsyncScope();
        return await count(scope.ServiceProvider.GetRequiredService<WikiDbContext>());
    }
}
