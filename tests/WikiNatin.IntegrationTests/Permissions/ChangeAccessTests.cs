using System.Net;
using System.Text.Json;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using WikiNatin.Data;
using WikiNatin.Web.Features.Permissions;
using WikiNatin.Web.Features.Sections;

namespace WikiNatin.IntegrationTests.Permissions;

// People change only what their level allows. Cora has one role.
//
//   Network
//     Wi-Fi      section
//       Reset    page, saved twice
//     Zones      section
//     About      page
public class ChangeAccessTests(PostgresFixture postgres) : IClassFixture<PostgresFixture>, IAsyncLifetime
{
    private TestApp app = null!;
    private HttpClient admin = null!;
    private HttpClient cora = null!;
    private long role;
    private long space;
    private long wifi;
    private long reset;
    private long zones;
    private long about;

    // Every form that changes content: the method that handles it, the level it needs, where it is sent, and its fields.
    private (string Handler, AccessLevel Needed, string Address, (string, string)[] Fields)[] Changes =>
    [
        ("Spaces.EditModel.OnPost", AccessLevel.Edit, $"/spaces/edit/{space}", [("Form.Name", "Changed")]),
        ("Spaces.DeleteModel.OnPost", AccessLevel.Manage, $"/spaces/delete/{space}", []),
        ("Sections.NewModel.OnPost", AccessLevel.Edit, $"/sections/new/{space}", [("Form.Name", "Changed")]),
        ("Sections.NewModel.OnPost", AccessLevel.Edit, $"/sections/new/{space}?section={wifi}", [("Form.Name", "Changed")]),
        ("Sections.RenameModel.OnPost", AccessLevel.Edit, $"/sections/rename/{wifi}", [("Form.Name", "Changed")]),
        ("Sections.DeleteModel.OnPost", AccessLevel.Manage, $"/sections/delete/{wifi}", []),
        ("Sections.ReorderModel.OnPost", AccessLevel.Edit, $"/sections/reorder/{wifi}", [("To", "Down")]),
        ("Sections.MoveModel.OnPost", AccessLevel.Manage, $"/sections/move/{reset}?to={zones}", []),
        ("Sections.CopyModel.OnPost", AccessLevel.Edit, $"/sections/copy/{reset}?to={zones}", [("Form.Name", "Changed")]),
        ("Pages.NewModel.OnPost", AccessLevel.Edit, $"/pages/new/{space}", [("Form.Title", "Changed")]),
        ("Pages.NewModel.OnPost", AccessLevel.Edit, $"/pages/new/{space}?section={wifi}", [("Form.Title", "Changed")]),
        ("Pages.NewModel.OnPostDraft", AccessLevel.Edit, $"/pages/new/{space}?handler=Draft", [("Form.Title", "Changed")]),
        ("Pages.EditModel.OnPost", AccessLevel.Edit, $"/pages/edit/{reset}", [("Form.Title", "Changed"), ("RevisionNumber", "2")]),
        ("Pages.EditModel.OnPostDraft", AccessLevel.Edit, $"/pages/edit/{reset}?handler=Draft", [("Form.Title", "Changed")]),
        ("Pages.DeleteModel.OnPost", AccessLevel.Manage, $"/pages/delete/{reset}", []),
        ("Pages.RevisionModel.OnPost", AccessLevel.Edit, $"/pages/history/{reset}/1", [("NewestNumber", "2")]),
        ("Permissions.AccessModel.OnPostSet", AccessLevel.Manage, $"/access?item={wifi}&handler=Set", [("isPrivate", "true")]),
    ];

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
        zones = await app.CreateSectionAsync(space, "Zones");
        about = await app.CreatePageAsync(space, "About");
        await admin.SubmitFormAsync($"/pages/edit/{reset}", ("Form.Title", "Reset"), ("RevisionNumber", "1"));
    }

    public async Task DisposeAsync() => await app.DisposeAsync();

    [Fact]
    public async Task Changes_are_refused_without_the_level_and_nothing_is_saved()
    {
        foreach (var level in new[] { AccessLevel.None, AccessLevel.View, AccessLevel.Edit })
        {
            await app.GiveAsync(role, AccessPlace.ForSpace(space), level);
            var before = await TakeSnapshotAsync();
            foreach (var (handler, needed, address, fields) in Changes.Where(change => change.Needed > level))
            {
                var expected = level == AccessLevel.None ? HttpStatusCode.NotFound : HttpStatusCode.Forbidden;

                Assert.Equal((level, address, expected), (level, address, (await SendAsync(cora, address, fields)).StatusCode));
                Assert.Equal((address, before), (address, await TakeSnapshotAsync()));
            }
        }
    }

    [Fact]
    public async Task Changes_are_saved_with_exactly_the_level_they_need()
    {
        // One at a time on new content, because some of them delete it.
        for (var index = 0; index < Changes.Length; index++)
        {
            space = await app.CreateSpaceAsync($"Space {index}");
            wifi = await app.CreateSectionAsync(space, "Wi-Fi");
            reset = await app.CreatePageAsync(space, "Reset", wifi);
            zones = await app.CreateSectionAsync(space, "Zones");
            await admin.SubmitFormAsync($"/pages/edit/{reset}", ("Form.Title", "Reset"), ("RevisionNumber", "1"));
            var (_, needed, address, fields) = Changes[index];
            await app.GiveAsync(role, AccessPlace.ForSpace(space), needed);
            var before = await TakeSnapshotAsync();

            var response = await SendAsync(cora, address, fields);

            Assert.True(response.IsSuccessStatusCode, $"{address} answered {response.StatusCode}.");
            Assert.NotEqual((address, before), (address, await TakeSnapshotAsync()));
        }
    }

    // A new form fails here until it is in the list above.
    [Fact]
    public void Every_form_that_changes_content_is_in_the_list()
    {
        string[] others =
        [
            "Spaces.NewModel.OnPost", // Needs no place, see HiddenContentTests.
            "Pages.NewModel.OnPostDeleteDraft", // Only someone's own draft.
            "Pages.EditModel.OnPostDeleteDraft",
            "Files.AddModel.OnPost", // Needs a real file, see AttachTests and ImageTests.
            "Files.LimitsModel.OnPost", // Only an Admin, see AttachTests.
        ];
        var handlers = typeof(AccessModel).Assembly.GetTypes()
            .Where(type => type.IsSubclassOf(typeof(PageModel))
                && type.Namespace!.Split('.')[^1] is "Spaces" or "Sections" or "Pages" or "Files" or "Permissions")
            .SelectMany(type => type.GetMethods()
                .Where(method => method.Name.StartsWith("OnPost", StringComparison.Ordinal))
                .Select(method => $"{type.Namespace!.Split('.')[^1]}.{type.Name}.{method.Name.Replace("Async", "")}"));

        Assert.Equal(
            Changes.Select(change => change.Handler).Concat(others).Distinct().Order(), handlers.Order());
    }

    [Theory]
    [InlineData(AccessLevel.View)]
    [InlineData(AccessLevel.Edit)]
    [InlineData(AccessLevel.Manage)]
    public async Task Pages_show_only_the_buttons_someone_can_use(AccessLevel level)
    {
        await app.GiveAsync(role, AccessPlace.ForSpace(space), level);
        var html = await cora.GetStringAsync($"/spaces/{space}?arrange=true")
            + await cora.GetStringAsync($"/spaces/{space}")
            + await cora.GetStringAsync($"/sections/{wifi}?arrange=true")
            + await cora.GetStringAsync($"/pages/{reset}")
            + await cora.GetStringAsync($"/pages/history/{reset}/1");

        foreach (var (needed, sign) in new[]
        {
            (AccessLevel.Edit, "href=\"/spaces/edit/"),
            (AccessLevel.Edit, "href=\"/sections/rename/"),
            (AccessLevel.Edit, "href=\"/sections/new/"),
            (AccessLevel.Edit, "href=\"/pages/new/"),
            (AccessLevel.Edit, "href=\"/pages/edit/"),
            (AccessLevel.Edit, "arrange=true\""),
            (AccessLevel.Edit, "action=\"/sections/reorder/"),
            (AccessLevel.Edit, "Restore"),
            (AccessLevel.Edit, "href=\"/sections/copy/"),
            (AccessLevel.Manage, "href=\"/spaces/delete/"),
            (AccessLevel.Manage, "href=\"/sections/delete/"),
            (AccessLevel.Manage, "href=\"/pages/delete/"),
            (AccessLevel.Manage, "href=\"/sections/move/"),
            (AccessLevel.Manage, "href=\"/access?"),
            (AccessLevel.Manage, "data-fixed=\"false\""), // Can be dragged to the sidebar (tree-drop.js).
        })
        {
            Assert.Equal((sign, level >= needed), (sign, html.Contains(sign)));
        }
    }

    [Theory]
    [InlineData("/spaces/edit/{0}", AccessLevel.Edit)]
    [InlineData("/spaces/delete/{0}", AccessLevel.Manage)]
    [InlineData("/sections/new/{0}", AccessLevel.Edit)]
    [InlineData("/pages/new/{0}", AccessLevel.Edit)]
    [InlineData("/sections/rename/{1}", AccessLevel.Edit)]
    [InlineData("/sections/delete/{1}", AccessLevel.Manage)]
    [InlineData("/sections/move/{1}", AccessLevel.Manage)]
    [InlineData("/pages/edit/{2}", AccessLevel.Edit)]
    [InlineData("/pages/delete/{2}", AccessLevel.Manage)]
    public async Task Form_does_not_open_one_level_short(string address, AccessLevel needed)
    {
        address = string.Format(null, address, space, wifi, reset);

        await app.GiveAsync(role, AccessPlace.ForSpace(space), needed - 1);
        Assert.Equal(HttpStatusCode.Forbidden, (await cora.GetAsync(address)).StatusCode);

        await app.GiveAsync(role, AccessPlace.ForSpace(space), needed);
        Assert.Equal(HttpStatusCode.OK, (await cora.GetAsync(address)).StatusCode);
    }

    [Fact]
    public async Task Moving_needs_manage_on_the_item_and_on_where_it_goes()
    {
        await app.GiveAsync(role, AccessPlace.ForNode(reset), AccessLevel.Manage);
        var address = $"/sections/move/{reset}?to={zones}&arrange=true";

        // Zones is hidden, as if it doesn't exist.
        Assert.Equal(HttpStatusCode.NotFound, (await cora.GetAsync(address)).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await SendAsync(cora, address)).StatusCode);

        await app.GiveAsync(role, AccessPlace.ForNode(zones), AccessLevel.Edit);
        var html = await cora.GetStringAsync(address);
        Assert.Contains("You need Manage here", html);
        Assert.Matches("<button[^>]* disabled", html);
        Assert.Equal(HttpStatusCode.Forbidden, (await SendAsync(cora, address)).StatusCode);
        Assert.Equal(wifi, await ReadAsync(db => db.Nodes.Where(node => node.Id == reset).Select(node => node.ParentId).SingleAsync()));

        await app.GiveAsync(role, AccessPlace.ForNode(zones), AccessLevel.Manage);
        var moved = await SendAsync(cora, address);

        // Wi-Fi, where it was, is hidden from Cora.
        Assert.Equal("/", moved.RequestMessage!.RequestUri!.AbsolutePath);
        Assert.Contains("Moved", await moved.Content.ReadAsStringAsync());
        Assert.Contains("Reset", await cora.GetStringAsync($"/sections/{zones}"));
    }

    [Fact]
    public async Task Changing_the_order_needs_edit_on_what_the_item_is_in()
    {
        await app.GiveAsync(role, AccessPlace.ForNode(wifi), AccessLevel.Manage);

        Assert.Equal(HttpStatusCode.Forbidden,
            (await SendAsync(cora, $"/sections/reorder/{wifi}", ("To", "Down"))).StatusCode);
    }

    [Fact]
    public async Task Changing_the_order_goes_past_hidden_items()
    {
        await app.GiveAsync(role, AccessPlace.ForSpace(space), AccessLevel.Edit);
        await ReadAsync(db => db.Nodes.Where(node => node.Id == zones)
            .ExecuteUpdateAsync(set => set.SetProperty(node => node.IsPrivate, true)));

        await SendAsync(cora, $"/sections/reorder/{about}", ("To", "Up"));
        Assert.Equal(["About", "Wi-Fi", "Zones"], await GetOrderAsync());

        // Next to something hidden: nothing happens, and nothing tells that it is there.
        await SendAsync(cora, $"/sections/reorder/{about}", ("To", "Below"), ("NeighborId", $"{zones}"));
        Assert.Equal(["About", "Wi-Fi", "Zones"], await GetOrderAsync());
    }

    [Fact]
    public async Task Deleting_names_a_hidden_section_only_when_something_in_it_can_be_viewed()
    {
        await app.GiveAsync(role, AccessPlace.ForNode(wifi), AccessLevel.Manage);
        var way = await app.CreateSectionAsync(space, "Way", wifi);
        var secret = await app.CreateSectionAsync(space, "Secret", wifi);
        var shared = await app.CreatePageAsync(space, "Shared", way);
        await app.CreatePageAsync(space, "Beside", way);
        await app.CreatePageAsync(space, "Codes", secret);
        await ReadAsync(db => db.Nodes.Where(node => node.Id == way || node.Id == secret)
            .ExecuteUpdateAsync(set => set.SetProperty(node => node.IsPrivate, true)));
        await app.GiveAsync(role, AccessPlace.ForNode(shared), AccessLevel.View);

        var html = await cora.GetStringAsync($"/sections/delete/{wifi}");
        var list = html[html.IndexOf("inside-list", StringComparison.Ordinal)..];

        Assert.Contains("Way</span>", list);
        Assert.Contains("Shared</a>", list);
        Assert.Contains("4 of them are limited", html);
        foreach (var hidden in new[] { "Beside", "Secret", "Codes", "more." })
        {
            Assert.DoesNotContain(hidden, list);
        }
    }

    [Fact]
    public async Task Deleting_says_that_hidden_items_go_too_and_leads_to_a_place_that_opens()
    {
        await app.GiveAsync(role, AccessPlace.ForNode(wifi), AccessLevel.Manage);
        Assert.DoesNotContain("limited", await cora.GetStringAsync($"/sections/delete/{wifi}"));
        await ReadAsync(db => db.Nodes.Where(node => node.Id == reset)
            .ExecuteUpdateAsync(set => set.SetProperty(node => node.IsPrivate, true)));

        var html = await cora.GetStringAsync($"/sections/delete/{wifi}");
        Assert.Contains("Pages: 1", html);
        Assert.Contains("1 of them are limited", html);
        Assert.DoesNotContain("Reset", html);
        var deleted = await cora.SubmitFormAsync($"/sections/delete/{wifi}");

        // Cora can't open the space.
        Assert.Equal("/", deleted.RequestMessage!.RequestUri!.AbsolutePath);
        Assert.Contains("Section deleted", await deleted.Content.ReadAsStringAsync());

        await app.GiveAsync(role, AccessPlace.ForNode(about), AccessLevel.Manage);
        var page = await cora.SubmitFormAsync($"/pages/delete/{about}");
        Assert.Equal((HttpStatusCode.OK, "/"), (page.StatusCode, page.RequestMessage!.RequestUri!.AbsolutePath));
    }

    [Fact]
    public async Task Losing_edit_while_writing_keeps_the_page_and_the_old_draft()
    {
        await app.GiveAsync(role, AccessPlace.ForSpace(space), AccessLevel.Edit);
        await SendAsync(cora, $"/pages/edit/{reset}?handler=Draft", ("Form.Title", "My draft"), ("RevisionNumber", "2"));
        await app.GiveAsync(role, AccessPlace.ForSpace(space), AccessLevel.View);

        Assert.Equal(HttpStatusCode.Forbidden,
            (await SendAsync(cora, $"/pages/edit/{reset}?handler=Draft", ("Form.Title", "More"))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await cora.GetAsync($"/pages/edit/{reset}")).StatusCode);

        await app.GiveAsync(role, AccessPlace.ForSpace(space), AccessLevel.Edit);
        Assert.Contains("My draft", await cora.GetStringAsync($"/pages/edit/{reset}"));
    }

    // Sends a form without opening its page, like someone who wrote the request by hand.
    private static async Task<HttpResponseMessage> SendAsync(
        HttpClient browser, string address, params (string, string)[] fields) =>
        await browser.PostAsync(address, new FormUrlEncodedContent(await browser.AddTokenAsync("/account", fields)));

    private Task<List<string>> GetOrderAsync() => ReadAsync(db => db.Nodes
        .Where(node => node.SpaceId == space && node.ParentId == null)
        .OrderBy(node => node.Position)
        .Select(node => node.Title)
        .ToListAsync());

    // Everything a change could touch, as text.
    private Task<string> TakeSnapshotAsync() => ReadAsync(async db => JsonSerializer.Serialize(new
    {
        Spaces = await db.Spaces.IgnoreQueryFilters().OrderBy(item => item.Id)
            .Select(item => new { item.Id, item.Name, item.Description, item.DeletedAt }).ToListAsync(),
        Nodes = await db.Nodes.IgnoreQueryFilters().OrderBy(item => item.Id)
            .Select(item => new { item.Id, item.ParentId, item.Title, item.Position, item.IsPrivate, item.DeletedAt }).ToListAsync(),
        Revisions = await db.PageRevisions.IgnoreQueryFilters().CountAsync(),
        Drafts = await db.PageDrafts.IgnoreQueryFilters().CountAsync(),
        Grants = await db.Grants.IgnoreQueryFilters().CountAsync(),
    }));

    private async Task<T> ReadAsync<T>(Func<WikiDbContext, Task<T>> read)
    {
        await using var scope = app.Services.CreateAsyncScope();
        return await read(scope.ServiceProvider.GetRequiredService<WikiDbContext>());
    }
}
