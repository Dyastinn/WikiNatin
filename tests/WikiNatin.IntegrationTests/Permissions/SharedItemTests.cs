using System.Net;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using WikiNatin.Data;
using WikiNatin.Web.Features.Permissions;
using WikiNatin.Web.Features.Shared;

namespace WikiNatin.IntegrationTests.Permissions;

// The way in for someone who can view a section or page, but not what it is in (D13). Cora has one role.
//
//   Network, "About Network"
//     Hardware       section
//       Printers     section
//         Paper      page
//       Cables       section
//     Wi-Fi          section
public class SharedItemTests(PostgresFixture postgres) : IClassFixture<PostgresFixture>, IAsyncLifetime
{
    private TestApp app = null!;
    private HttpClient admin = null!;
    private HttpClient cora = null!;
    private long role;
    private long space;
    private long hardware;
    private long printers;
    private long paper;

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

        space = await app.CreateSpaceAsync("Network", "About Network");
        hardware = await app.CreateSectionAsync(space, "Hardware");
        printers = await app.CreateSectionAsync(space, "Printers", hardware);
        paper = await app.CreatePageAsync(space, "Paper", printers);
        await app.CreateSectionAsync(space, "Cables", hardware);
        await app.CreateSectionAsync(space, "Wi-Fi");
    }

    public async Task DisposeAsync() => await app.DisposeAsync();

    [Fact]
    public async Task Section_given_alone_can_be_reached_from_home()
    {
        await app.GiveAsync(role, AccessPlace.ForNode(printers), AccessLevel.View);

        var home = await cora.GetStringAsync("/");
        Assert.Contains("Shared with you", home);
        Assert.Contains("Network › Hardware", WebUtility.HtmlDecode(home));
        Assert.DoesNotContain("Ask an Admin", home);
        Assert.DoesNotContain("Paper", GetShared(home)); // It is in Printers.
        AssertHidesTheRest(home);

        var link = Regex.Match(home, "href=\"(/sections/[^\"]+)\"").Groups[1].Value;
        Assert.Contains("Paper", await cora.GetStringAsync(link));
        Assert.Equal(HttpStatusCode.NotFound, (await cora.GetAsync($"/spaces/{space}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await cora.GetAsync($"/sections/{hardware}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await cora.GetAsync($"/sections/tree/{hardware}")).StatusCode);
    }

    [Fact]
    public async Task Sidebar_names_what_is_above_without_links()
    {
        await app.GiveAsync(role, AccessPlace.ForNode(printers), AccessLevel.Manage);

        foreach (var address in new[] { $"/sections/{printers}", $"/pages/{paper}", $"/access?item={printers}" })
        {
            var html = await cora.GetStringAsync(address);
            var tree = html[html.IndexOf("id=\"tree\"", StringComparison.Ordinal)..];
            Assert.Matches("<span class=\"tree-link tree-space\"[^>]*>.*Network</span>", tree);
            Assert.Matches("<span class=\"tree-link\"[^>]*>.*Hardware</span>", tree);
            Assert.Contains($"href=\"/sections/{printers}/printers\"", tree);
            Assert.DoesNotContain($"/sections/{hardware}", html);
            AssertHidesTheRest(html);
        }
    }

    [Fact]
    public async Task Page_in_a_private_section_is_shared_although_the_space_is_open()
    {
        await app.GiveAsync(role, AccessPlace.ForSpace(space), AccessLevel.View);
        await SetPrivateAsync(hardware);
        await app.GiveAsync(role, AccessPlace.ForNode(paper), AccessLevel.View);

        var home = await cora.GetStringAsync("/");
        Assert.Contains("About Network", await cora.GetStringAsync("/spaces"));
        Assert.Contains("Network › Hardware › Printers", WebUtility.HtmlDecode(home));

        // The sidebar leads there too, from the space. That a name has a lock isn't told.
        var html = await cora.GetStringAsync($"/spaces/{space}");
        Assert.Contains($"href=\"/pages/{paper}/paper\"", html);
        Assert.Contains("Hardware</span>", html);
        Assert.DoesNotContain("private-icon", html);
        Assert.DoesNotContain("Cables", html);
    }

    [Fact]
    public async Task Opening_a_section_in_the_sidebar_shows_the_names_inside_too()
    {
        await app.GiveAsync(role, AccessPlace.ForSpace(space), AccessLevel.View);
        await SetPrivateAsync(printers);
        await app.GiveAsync(role, AccessPlace.ForNode(paper), AccessLevel.View);

        var inside = await cora.GetStringAsync($"/sections/tree/{hardware}");

        Assert.Contains("Printers</span>", inside);
        Assert.Contains($"href=\"/pages/{paper}/paper\"", inside);
        Assert.Contains("Cables</a>", inside);
        Assert.DoesNotContain("Wi-Fi", inside);
    }

    [Fact]
    public async Task Nothing_is_listed_twice()
    {
        await app.GiveAsync(role, AccessPlace.ForSpace(space), AccessLevel.View);
        await app.GiveAsync(role, AccessPlace.ForNode(printers), AccessLevel.Edit);

        Assert.DoesNotContain("Shared with you", await cora.GetStringAsync("/"));
        Assert.DoesNotContain("Shared with you", await admin.GetStringAsync("/"));
    }

    [Fact]
    public async Task Long_list_is_split_and_deleted_items_are_gone()
    {
        for (var number = 0; number <= PagedList.PageSize; number++)
        {
            await app.GiveAsync(role, AccessPlace.ForNode(await app.CreatePageAsync(space, $"Note {number:00}", hardware)), AccessLevel.View);
        }

        Assert.DoesNotContain("Note 50", GetShared(await cora.GetStringAsync("/")));
        Assert.Contains("href=\"?s=2\"", await cora.GetStringAsync("/"));
        Assert.Contains("Note 50", GetShared(await cora.GetStringAsync("/?s=2")));

        await admin.SubmitFormAsync($"/sections/delete/{hardware}");
        Assert.DoesNotContain("Shared with you", await cora.GetStringAsync("/"));
    }

    [Fact]
    public async Task Section_inside_a_hidden_one_can_be_chosen_to_move_to()
    {
        await app.GiveAsync(role, AccessPlace.ForNode(printers), AccessLevel.Manage);
        var page = await app.CreatePageAsync(space, "Toner", hardware);
        await app.GiveAsync(role, AccessPlace.ForNode(page), AccessLevel.Manage);

        var html = await cora.GetStringAsync($"/sections/move/{page}");
        Assert.Contains($"href=\"/sections/move/{page}?to={printers}\"", html);
        AssertHidesTheRest(html);

        await cora.SubmitFormAsync($"/sections/move/{page}?to={printers}");
        Assert.Contains("Toner", await cora.GetStringAsync($"/sections/{printers}"));
    }

    // Without the other lists of the home page, such as the updated pages.
    private static string GetShared(string home) => home[home.IndexOf("Shared with you", StringComparison.Ordinal)..];

    private static void AssertHidesTheRest(string html)
    {
        foreach (var name in new[] { "Cables", "Wi-Fi", "About Network" })
        {
            Assert.DoesNotContain(name, html);
        }
    }

    private async Task SetPrivateAsync(long id)
    {
        await using var scope = app.Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<WikiDbContext>().Nodes.Where(node => node.Id == id)
            .ExecuteUpdateAsync(set => set.SetProperty(node => node.IsPrivate, true));
    }
}
