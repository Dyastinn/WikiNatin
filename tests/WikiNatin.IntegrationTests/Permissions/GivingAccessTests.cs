using System.Net;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using WikiNatin.Data;

namespace WikiNatin.IntegrationTests.Permissions;

// The access page. What each level allows is in AccessTests.
public class GivingAccessTests(PostgresFixture postgres) : IClassFixture<PostgresFixture>, IAsyncLifetime
{
    private TestApp app = null!;
    private HttpClient admin = null!;
    private HttpClient cora = null!;
    private long coraId;
    private long space;
    private long section;
    private long page;
    private long it;
    private long hr;

    public async Task InitializeAsync()
    {
        app = await postgres.StartAppAsync();
        admin = app.CreateClient();
        cora = app.CreateSignedOutClient();
        cora.DefaultRequestHeaders.Add("Cookie", await app.CreateUserAsync("Cora"));
        coraId = await ReadAsync(db => db.Users.Where(user => user.Name == "Cora").Select(user => user.Id).SingleAsync());
        space = await app.CreateSpaceAsync("Network");
        section = await app.CreateSectionAsync(space, "Wi-Fi");
        page = await app.CreatePageAsync(space, "Reset", section);
        it = await CreateRoleAsync("IT");
        hr = await CreateRoleAsync("HR");
        await AddMemberAsync(it, coraId);
    }

    public async Task DisposeAsync() => await app.DisposeAsync();

    [Fact]
    public async Task Access_can_be_given_changed_and_taken_away_on_every_kind_of_place()
    {
        foreach (var place in new[] { $"space={space}", $"item={section}", $"item={page}" })
        {
            Assert.Equal(HttpStatusCode.NotFound, (await cora.GetAsync($"/access?{place}")).StatusCode);

            Assert.Contains("Access saved", await ReadHtmlAsync(await SetAsync(admin, place, it, "View")));
            Assert.Equal(HttpStatusCode.Forbidden, (await cora.GetAsync($"/access?{place}")).StatusCode);

            await SetAsync(admin, place, it, "Manage");
            Assert.Equal(HttpStatusCode.OK, (await cora.GetAsync($"/access?{place}")).StatusCode);
            Assert.Equal(1, await ReadAsync(db => db.Grants.CountAsync()));

            Assert.Contains("Access saved", await ReadHtmlAsync(await SetAsync(admin, place, it, "None")));
            Assert.Equal(HttpStatusCode.NotFound, (await cora.GetAsync($"/access?{place}")).StatusCode);
        }
    }

    [Theory]
    [InlineData("View")]
    [InlineData("Edit")]
    public async Task Only_manage_can_change_access(string level)
    {
        await SetAsync(admin, $"space={space}", it, level);

        foreach (var place in new[] { $"space={space}", $"item={section}" })
        {
            Assert.Equal(HttpStatusCode.Forbidden, (await cora.GetAsync($"/access?{place}")).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await SetAsync(cora, place, it, "Manage")).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await SetAsync(cora, place, it, "None")).StatusCode);
        }

        Assert.Equal(HttpStatusCode.Forbidden, (await SetPrivateAsync(cora, section, true)).StatusCode);
        Assert.Equal(level, (await ReadAsync(db => db.Grants.SingleAsync())).Level.ToString());
        Assert.False(await ReadAsync(db => db.Nodes.AnyAsync(node => node.IsPrivate)));
    }

    [Fact]
    public async Task Without_access_a_place_looks_like_it_does_not_exist()
    {
        foreach (var place in new[] { $"space={space}", $"item={section}", "space=999", "item=999" })
        {
            Assert.Equal((place, HttpStatusCode.NotFound), (place, (await cora.GetAsync($"/access?{place}")).StatusCode));
            Assert.Equal((place, HttpStatusCode.NotFound), (place, (await SetAsync(cora, place, it, "Manage")).StatusCode));
        }

        Assert.Equal(HttpStatusCode.NotFound, (await SetPrivateAsync(cora, section, true)).StatusCode);
        Assert.Equal(0, await ReadAsync(db => db.Grants.CountAsync()));
    }

    [Fact]
    public async Task Someone_with_manage_makes_a_section_private_and_keeps_access()
    {
        await SetAsync(admin, $"space={space}", it, "Manage");
        await SetAsync(admin, $"space={space}", hr, "Edit");

        var html = await ReadHtmlAsync(await SetPrivateAsync(cora, section, true));

        Assert.Contains("Access saved", html);
        Assert.Matches("name=\"isPrivate\" value=\"true\" checked", html);
        var kept = await ReadAsync(db => db.Grants.SingleAsync(grant => grant.NodeId == section));
        Assert.Equal((it, AccessLevel.Manage), (kept.RoleId, kept.Level));
        Assert.Contains("Limited</span>", await admin.GetStringAsync($"/sections/{section}"));

        Assert.Matches("name=\"isPrivate\" value=\"false\" checked", await ReadHtmlAsync(await SetPrivateAsync(cora, section, false)));
        Assert.False(await ReadAsync(db => db.Nodes.AnyAsync(node => node.IsPrivate)));
    }

    [Fact]
    public async Task Roles_and_everyone_else_are_saved_together()
    {
        await SetAsync(admin, $"space={space}", it, "Manage");
        await SetAsync(admin, $"item={section}", hr, "View");
        Assert.Contains("Same as the space", await cora.GetStringAsync($"/access?item={section}"));
        Assert.Contains("Same as “Wi-Fi”", WebUtility.HtmlDecode(await cora.GetStringAsync($"/access?item={page}")));
        Assert.DoesNotContain("name=\"isPrivate\"", await cora.GetStringAsync($"/access?space={space}"));

        await PostAsync(cora, $"item={section}", "Set",
            ("Roles[0].Id", $"{hr}"), ("Roles[0].Before", "View"), ("Roles[0].Level", "Edit"),
            ("isPrivate", "true"), ("wasPrivate", "false"));

        Assert.Equal([(it, AccessLevel.Manage), (it, AccessLevel.Manage), (hr, AccessLevel.Edit)], await GetGrantsAsync());
        Assert.True(await ReadAsync(db => db.Nodes.AnyAsync(node => node.Id == section && node.IsPrivate)));

        // Someone who opened the page before it was closed saves another change. It stays closed.
        await PostAsync(admin, $"item={section}", "Set",
            ("Roles[0].Id", $"{hr}"), ("Roles[0].Before", "View"), ("Roles[0].Level", "Manage"),
            ("isPrivate", "false"), ("wasPrivate", "false"));
        Assert.True(await ReadAsync(db => db.Nodes.AnyAsync(node => node.Id == section && node.IsPrivate)));
    }

    [Fact]
    public async Task Closing_does_not_undo_a_level_that_was_just_chosen()
    {
        await SetAsync(admin, $"space={space}", it, "Manage");

        var html = await ReadHtmlAsync(await PostAsync(cora, $"item={section}", "Set",
            ("Roles[0].Id", $"{it}"), ("Roles[0].Before", "None"), ("Roles[0].Level", "View"),
            ("isPrivate", "true"), ("wasPrivate", "false")));

        Assert.Contains("you would lose access yourself", html);
        Assert.False(await ReadAsync(db => db.Nodes.AnyAsync(node => node.IsPrivate)));
        Assert.Equal(1, await ReadAsync(db => db.Grants.CountAsync()));
    }

    [Fact]
    public async Task Private_keeps_the_role_with_the_fewest_people()
    {
        var other = await CreateUserAsync("Ben");
        await AddMemberAsync(it, other);
        await AddMemberAsync(hr, coraId);
        await SetAsync(admin, $"space={space}", it, "Manage");
        await SetAsync(admin, $"item={section}", hr, "Manage");

        await SetPrivateAsync(cora, page, true);

        Assert.Equal(hr, (await ReadAsync(db => db.Grants.SingleAsync(grant => grant.NodeId == page))).RoleId);
        Assert.Equal(AccessLevel.None, await GetLevelAsync(other, page));
        Assert.Equal(AccessLevel.Manage, await GetLevelAsync(coraId, page));
    }

    [Fact]
    public async Task Nobody_takes_away_their_own_access_by_accident()
    {
        await SetAsync(admin, $"item={section}", it, "Manage");

        var lowered = await SetAsync(cora, $"item={section}", it, "View");
        var removed = await SetAsync(cora, $"item={section}", it, "None");

        Assert.Contains("you would lose access yourself", await ReadHtmlAsync(lowered));
        Assert.Contains("you would lose access yourself", await ReadHtmlAsync(removed));
        Assert.Equal(AccessLevel.Manage, (await ReadAsync(db => db.Grants.SingleAsync())).Level);

        // With the same level from above, nothing is lost.
        await SetAsync(admin, $"space={space}", it, "Manage");
        Assert.Contains("Access saved", await ReadHtmlAsync(
            await SetAsync(cora, $"item={section}", it, "None")));
    }

    [Fact]
    public async Task Bad_input_is_refused()
    {
        var place = $"space={space}";
        foreach (var level in new[] { "7", "Boss", "" })
        {
            Assert.Equal((level, HttpStatusCode.BadRequest), (level, (await SetAsync(admin, place, it, level)).StatusCode));
        }

        var adminRole = await ReadAsync(db => db.Roles.Where(role => role.Name == Role.Admin).Select(role => role.Id).SingleAsync());
        Assert.Equal(HttpStatusCode.NotFound, (await SetAsync(admin, place, 999, "View")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await SetAsync(admin, place, adminRole, "View")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await SetAsync(admin, $"{place}&item={section}", it, "View")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await admin.GetAsync("/access")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await PostAsync(admin, $"item={section}", "Set")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await PostAsync(admin, $"item={section}", "Set", ("isPrivate", "maybe"))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest,
            (await admin.PostAsync($"/access?{place}&handler=Set", new FormUrlEncodedContent([]))).StatusCode);
        Assert.Equal(0, await ReadAsync(db => db.Grants.CountAsync()));
    }

    [Fact]
    public async Task Access_button_is_only_for_who_can_manage()
    {
        await SetAsync(admin, $"space={space}", it, "Edit");
        foreach (var address in new[] { $"/spaces/{space}", $"/sections/{section}", $"/pages/{page}" })
        {
            Assert.Contains("href=\"/access?", await admin.GetStringAsync(address));
            Assert.DoesNotContain("href=\"/access?", await cora.GetStringAsync(address));
        }
    }

    [Fact]
    public async Task Several_roles_are_saved_together_or_not_at_all()
    {
        await SetAsync(admin, $"space={space}", it, "Manage");
        await SetAsync(admin, $"space={space}", hr, "View");
        var html = await cora.GetStringAsync($"/access?space={space}");
        Assert.Matches("(?s)value=\"View\" checked=\"checked\" aria-label=\"HR: View\".*value=\"Manage\" checked=\"checked\" aria-label=\"IT: Manage\"", html);

        // One of them would take away the manage level of the user, so neither is saved.
        await PostAsync(cora, $"space={space}", "Set",
            ("Roles[0].Id", $"{hr}"), ("Roles[0].Before", "View"), ("Roles[0].Level", "Edit"),
            ("Roles[1].Id", $"{it}"), ("Roles[1].Before", "Manage"), ("Roles[1].Level", "None"));
        Assert.Equal([(it, AccessLevel.Manage), (hr, AccessLevel.View)], await GetGrantsAsync());

        // A row nobody touched stays as it is now, not as it was when the page was opened.
        await PostAsync(cora, $"space={space}", "Set",
            ("Roles[0].Id", $"{hr}"), ("Roles[0].Before", "View"), ("Roles[0].Level", "Edit"),
            ("Roles[1].Id", $"{it}"), ("Roles[1].Before", "View"), ("Roles[1].Level", "View"));
        Assert.Equal([(it, AccessLevel.Manage), (hr, AccessLevel.Edit)], await GetGrantsAsync());
    }

    [Fact]
    public async Task Access_from_above_is_listed_with_where_it_comes_from()
    {
        var other = await app.CreateSectionAsync(space, "Servers");
        await SetAsync(admin, $"space={space}", it, "View");
        await SetAsync(admin, $"item={section}", hr, "Manage");
        await SetAsync(admin, $"item={other}", await CreateRoleAsync("Next door"), "View");

        var html = await admin.GetStringAsync($"/access?item={page}");
        Assert.Matches($"(?s)Admin</span>.*Always.*HR</span>.*From\\s+<a href=\"/access\\?item={section}\">Wi-Fi</a>.*>Manage<"
            + $".*IT</span>.*From\\s+<a href=\"/access\\?space={space}\">Network</a>.*>View<", html);
        Assert.DoesNotContain("Next door</span>", html);

        // Someone who can't manage the place above only sees its name.
        await AddMemberAsync(hr, coraId);
        var hers = await cora.GetStringAsync($"/access?item={page}");
        Assert.Contains($"/access?item={section}\"", hers);
        Assert.DoesNotContain($"/access?space={space}\"", hers);

        await SetPrivateAsync(admin, section, true);
        html = await admin.GetStringAsync($"/access?item={page}");
        Assert.Contains("HR</span>", html);
        Assert.DoesNotContain("IT</span>", html);
    }

    [Fact]
    public async Task Role_with_access_in_several_ways_is_listed_once_with_the_highest_level()
    {
        await SetAsync(admin, $"space={space}", it, "Edit");
        await SetAsync(admin, $"item={page}", it, "View");
        await ReadAsync(db => db.Roles.Where(role => role.Id == it)
            .ExecuteUpdateAsync(set => set.SetProperty(role => role.AllSpacesLevel, AccessLevel.View)));
        await app.CreateUserAsync("Gone");
        await AddMemberAsync(it, await ReadAsync(db => db.Users.Where(user => user.Name == "Gone").Select(user => user.Id).SingleAsync()));
        await ReadAsync(db => db.Users.Where(user => user.Name == "Gone")
            .ExecuteUpdateAsync(set => set.SetProperty(user => user.DisabledAt, DateTimeOffset.UtcNow)));

        var html = await admin.GetStringAsync($"/access?item={page}");
        var list = Regex.Replace(html[html.IndexOf("access-list", StringComparison.Ordinal)..], "<[^>]*>|&nbsp;|\\s+", " ");

        // Nearest first. Only people who can sign in are counted.
        Assert.Matches("IT +Added here +· View +From +Network +· Edit +From +All spaces +· View +Edit +People: 1", list);
        Assert.Contains($"href=\"/roles/{it}\"", html);

        // Only Admin can change what a role has in all spaces.
        await AddMemberAsync(hr, coraId);
        await SetAsync(admin, $"space={space}", hr, "Manage");
        var hers = await cora.GetStringAsync($"/access?item={page}");
        Assert.Contains("All spaces", hers);
        Assert.DoesNotContain($"/roles/{it}\"", hers);
    }

    [Fact]
    public async Task Members_can_be_added_and_removed_on_the_role_page()
    {
        await AddMemberAsync(hr, coraId);
        await AddMemberAsync(hr, coraId);
        Assert.Equal([it, hr], await GetRolesAsync(coraId));
        Assert.Contains("Cora</a>", await admin.GetStringAsync($"/roles/{hr}"));

        await PostToRoleAsync(admin, hr, "RemoveMember", coraId);
        Assert.Equal([it], await GetRolesAsync(coraId));

        Assert.Equal(HttpStatusCode.NotFound, (await PostToRoleAsync(admin, hr, "AddMember", 999)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await PostToRoleAsync(admin, 999, "AddMember", coraId)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await PostToRoleAsync(cora, hr, "AddMember", coraId)).StatusCode);
        Assert.Equal([it], await GetRolesAsync(coraId));
    }

    [Fact]
    public async Task Last_admin_cannot_be_removed_on_the_role_page()
    {
        var role = await ReadAsync(db => db.Roles.Where(role => role.Name == Role.Admin).Select(role => role.Id).SingleAsync());
        var self = await ReadAsync(db => db.UserRoles.Where(member => member.RoleId == role).Select(member => member.UserId).SingleAsync());

        var html = await ReadHtmlAsync(await PostToRoleAsync(admin, role, "RemoveMember", self));

        Assert.Contains("This is the last Admin.", html);
        Assert.Equal([role], await GetRolesAsync(self));
    }

    private Task<List<(long, AccessLevel)>> GetGrantsAsync() => ReadAsync(async db =>
        (await db.Grants.OrderBy(grant => grant.RoleId).ToListAsync()).ConvertAll(grant => (grant.RoleId, grant.Level)));

    private static Task<string> ReadHtmlAsync(HttpResponseMessage response) => response.Content.ReadAsStringAsync();

    private Task<HttpResponseMessage> SetAsync(HttpClient browser, string place, long role, string level) =>
        PostAsync(browser, place, "Set", ("Roles[0].Id", $"{role}"), ("Roles[0].Level", level),
            ("Roles[0].Before", level == "None" ? "View" : "None"));

    private Task<HttpResponseMessage> SetPrivateAsync(HttpClient browser, long item, bool isPrivate) =>
        PostAsync(browser, $"item={item}", "Set",
            ("isPrivate", isPrivate ? "true" : "false"), ("wasPrivate", isPrivate ? "false" : "true"));

    private Task<HttpResponseMessage> PostAsync(
        HttpClient browser, string place, string handler, params (string Name, string Value)[] fields) =>
        SendAsync(browser, $"/access?{place}&handler={handler}", fields);

    private Task<HttpResponseMessage> PostToRoleAsync(HttpClient browser, long role, string handler, long user) =>
        SendAsync(browser, $"/roles/{role}?handler={handler}", ("userId", $"{user}"));

    // With the token of a page everyone can open.
    private static async Task<HttpResponseMessage> SendAsync(
        HttpClient browser, string address, params (string Name, string Value)[] fields) =>
        await browser.PostAsync(address, new FormUrlEncodedContent(await browser.AddTokenAsync("/password", fields)));

    private async Task AddMemberAsync(long role, long user) =>
        Assert.True((await PostToRoleAsync(admin, role, "AddMember", user)).IsSuccessStatusCode);

    private async Task<long> CreateRoleAsync(string name)
    {
        await admin.SubmitFormAsync("/roles/new", ("Form.Name", name));
        return await ReadAsync(db => db.Roles.Where(role => role.Name == name).Select(role => role.Id).SingleAsync());
    }

    private async Task<long> CreateUserAsync(string name)
    {
        await app.CreateUserAsync(name);
        return await ReadAsync(db => db.Users.Where(user => user.Name == name).Select(user => user.Id).SingleAsync());
    }

    private Task<List<long>> GetRolesAsync(long user) => ReadAsync(db => db.UserRoles
        .Where(member => member.UserId == user).Select(member => member.RoleId).Order().ToListAsync());

    private Task<AccessLevel> GetLevelAsync(long user, long item) => ReadAsync(db => db.Nodes
        .Where(node => node.Id == item).Select(node => db.AccessToNode(user, node.Id)).SingleAsync());

    private async Task<TResult> ReadAsync<TResult>(Func<WikiDbContext, Task<TResult>> read)
    {
        await using var scope = app.Services.CreateAsyncScope();
        return await read(scope.ServiceProvider.GetRequiredService<WikiDbContext>());
    }
}
