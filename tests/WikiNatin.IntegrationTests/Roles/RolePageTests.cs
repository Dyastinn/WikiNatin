using System.Net;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using WikiNatin.Data;
using WikiNatin.Web.Features.Permissions;

namespace WikiNatin.IntegrationTests.Roles;

// The page of a role, and what someone can do who manages users but isn't Admin (D16).
public class RolePageTests(PostgresFixture postgres) : IClassFixture<PostgresFixture>, IAsyncLifetime
{
    private TestApp app = null!;
    private HttpClient admin = null!;
    private HttpClient cora = null!;
    private long adminRole;
    private long adminId;
    private long coraId;
    private long benId;
    private long network;
    private long other;
    private long it;
    private long managers;

    public async Task InitializeAsync()
    {
        app = await postgres.StartAppAsync();
        admin = app.CreateClient();
        adminRole = await ReadAsync(db => db.Roles.Select(role => role.Id).SingleAsync());
        adminId = await ReadAsync(db => db.Users.Select(user => user.Id).SingleAsync());
        cora = app.CreateSignedOutClient();
        cora.DefaultRequestHeaders.Add("Cookie", await app.CreateUserAsync("Cora"));
        coraId = await GetUserIdAsync("Cora");
        await app.CreateUserAsync("Ben");
        benId = await GetUserIdAsync("Ben");
        network = await app.CreateSpaceAsync("Network");
        other = await app.CreateSpaceAsync("Other");
        it = await CreateRoleAsync(admin, "IT");
        managers = await CreateRoleAsync(admin, "Office managers");
        await SaveAccessAsync(admin, managers, "None", ("CanManageUsers", "true"));
        await PostAsync(admin, $"/roles/{managers}?handler=AddMember", ("userId", $"{coraId}"));
    }

    public async Task DisposeAsync() => await app.DisposeAsync();

    [Fact]
    public async Task Access_and_abilities_are_saved_and_shown()
    {
        var saved = await SaveAccessAsync(admin, it, "View",
            ("Spaces[0].Id", $"{network}"), ("Spaces[0].Before", "None"), ("Spaces[0].Level", "Edit"),
            ("Spaces[1].Id", $"{other}"), ("Spaces[1].Before", "None"), ("Spaces[1].Level", "None"),
            ("CanCreateSpaces", "true"));

        var html = await saved.Content.ReadAsStringAsync();
        Assert.Contains("Access saved", html);
        foreach (var chosen in new[] { "All spaces: View", "Network: Edit", "Other: None" })
        {
            Assert.Matches($"checked=\"checked\" aria-label=\"{chosen}\"", html);
        }

        Assert.Matches("name=\"CanCreateSpaces\" value=\"true\" checked", html);
        Assert.DoesNotMatch("name=\"CanManageUsers\" value=\"true\" checked", html);
        Assert.Equal((network, AccessLevel.Edit), await ReadAsync(async db =>
        {
            var grant = await db.Grants.SingleAsync();
            return (grant.SpaceId!.Value, grant.Level);
        }));

        await SaveAccessAsync(admin, it, "None",
            ("Spaces[0].Id", $"{network}"), ("Spaces[0].Before", "Edit"), ("Spaces[0].Level", "None"));
        Assert.Equal(0, await ReadAsync(db => db.Grants.CountAsync()));
        Assert.False(await ReadAsync(db => db.Roles.AnyAsync(role => role.CanCreateSpaces || role.AllSpacesLevel > 0)));
    }

    [Fact]
    public async Task All_spaces_includes_a_space_that_is_made_later()
    {
        await PostAsync(admin, $"/roles/{it}?handler=AddMember", ("userId", $"{benId}"));
        await SaveAccessAsync(admin, it, "Edit");
        var later = await app.CreateSpaceAsync("Later");

        Assert.Equal(AccessLevel.Edit, await ReadAsync(db =>
            db.Spaces.Where(space => space.Id == later).Select(space => db.AccessToSpace(benId, space.Id)).SingleAsync()));

        foreach (var place in new[] { $"space={later}", $"item={await app.CreatePageAsync(later, "Page")}" })
        {
            Assert.Matches($"(?s)IT</span>.*From\\s+<a href=\"/roles/{it}\">All spaces</a>.*>Edit<",
                await admin.GetStringAsync($"/access?{place}"));
        }
    }

    [Fact]
    public async Task Making_something_private_keeps_a_role_with_all_spaces()
    {
        var section = await app.CreateSectionAsync(network, "Passwords");
        await PostAsync(admin, $"/roles/{it}?handler=AddMember", ("userId", $"{coraId}"));
        await SaveAccessAsync(admin, it, "Manage");

        await PostAsync(cora, $"/access?item={section}&handler=Set", ("isPrivate", "true"), ("wasPrivate", "false"));

        var kept = await ReadAsync(db => db.Grants.SingleAsync());
        Assert.Equal((it, section, AccessLevel.Manage), (kept.RoleId, kept.NodeId!.Value, kept.Level));
        Assert.DoesNotContain("All spaces", await admin.GetStringAsync($"/access?item={section}"));
    }

    [Fact]
    public async Task Sections_and_pages_of_the_role_are_listed()
    {
        var section = await app.CreateSectionAsync(network, "Wi-Fi");
        var page = await app.CreatePageAsync(network, "Reset", section);
        foreach (var item in new[] { section, page })
        {
            await PostAsync(admin, $"/access?item={item}&handler=Set", ("Roles[0].Id", $"{it}"), ("Roles[0].Level", "Edit"));
        }

        Assert.Matches($"(?s)/access\\?item={page}\">Reset</a><small>Network · Can edit</small>.*/access\\?item={section}\">Wi-Fi</a>",
            await admin.GetStringAsync($"/roles/{it}"));

        await admin.SubmitFormAsync($"/pages/delete/{page}");
        Assert.DoesNotContain("Reset", await admin.GetStringAsync($"/roles/{it}"));
    }

    [Fact]
    public async Task Access_to_a_section_can_be_removed_on_the_role_page()
    {
        var section = await app.CreateSectionAsync(network, "Wi-Fi");
        var page = await app.CreatePageAsync(network, "Reset", section);
        foreach (var (item, role) in new[] { (section, it), (page, it), (section, managers) })
        {
            await PostAsync(admin, $"/access?item={item}&handler=Set", ("Roles[0].Id", $"{role}"), ("Roles[0].Level", "Manage"));
        }

        // Cora manages users, and this section, but not what roles can open.
        await AssertRefusedAsync($"/roles/{it}?handler=RemoveItem", ("itemId", $"{section}"));
        Assert.Equal(3, await ReadAsync(db => db.Grants.CountAsync()));

        var html = await (await PostAsync(admin, $"/roles/{it}?handler=RemoveItem", ("itemId", $"{section}"))).Content.ReadAsStringAsync();
        Assert.Contains("Access removed", html);
        Assert.DoesNotContain("Wi-Fi", html);
        Assert.Contains("Reset", html);
        Assert.Equal([(it, page), (managers, section)], await ReadAsync(async db =>
            (await db.Grants.OrderBy(grant => grant.RoleId).ToListAsync()).ConvertAll(grant => (grant.RoleId, grant.NodeId!.Value))));

        Assert.Equal(HttpStatusCode.NotFound,
            (await PostAsync(admin, $"/roles/{it}?handler=RemoveItem", ("itemId", "999"))).StatusCode);
    }

    [Fact]
    public async Task Bad_access_input_is_refused()
    {
        foreach (var level in new[] { "", "7", "Boss" })
        {
            Assert.Equal((level, HttpStatusCode.BadRequest), (level, (await SaveAccessAsync(admin, it, level)).StatusCode));
        }

        Assert.Equal(HttpStatusCode.BadRequest, (await PostAsync(admin, $"/roles/{it}?handler=Access")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest,
            (await SaveAccessAsync(admin, it, "View", ("Spaces[0].Id", $"{network}"))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await SaveAccessAsync(admin, 999, "View")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await SaveAccessAsync(admin, adminRole, "View")).StatusCode);
        Assert.False(await ReadAsync(db => db.Roles.AnyAsync(role => role.AllSpacesLevel > 0)));

        // A space that was deleted in the meantime, and the same one twice.
        Assert.True((await SaveAccessAsync(admin, it, "None",
            ("Spaces[0].Id", "999"), ("Spaces[0].Level", "View"),
            ("Spaces[1].Id", $"{network}"), ("Spaces[1].Level", "View"),
            ("Spaces[2].Id", $"{network}"), ("Spaces[2].Level", "Edit"))).IsSuccessStatusCode);
        Assert.Equal(AccessLevel.View, (await ReadAsync(db => db.Grants.SingleAsync())).Level);
    }

    [Fact]
    public async Task Someone_who_manages_users_can_do_that()
    {
        Assert.Contains("Settings</a>", await cora.GetStringAsync("/"));

        var made = await CreateRoleAsync(cora, "Interns");
        await PostAsync(cora, $"/roles/{made}?handler=AddMember", ("userId", $"{benId}"));
        Assert.Contains("Ben</a>", await cora.GetStringAsync($"/roles/{made}"));
        await cora.SubmitFormAsync($"/roles/edit/{made}", ("Form.Name", "Trainees"));
        await cora.SubmitFormAsync("/users/new",
            ("Form.Name", "Dan"), ("Form.Email", "dan@example.com"), ("RoleIds", $"{made}"));
        Assert.Equal(2, await ReadAsync(db => db.UserRoles.CountAsync(member => member.RoleId == made)));
        Assert.Contains("<code>", await (await PostAsync(cora, $"/users/reset-password/{benId}")).Content.ReadAsStringAsync());
        await cora.SubmitFormAsync($"/roles/delete/{made}");
        Assert.False(await ReadAsync(db => db.Roles.AnyAsync(role => role.Id == made)));
    }

    [Fact]
    public async Task Someone_who_manages_users_cannot_see_or_change_what_roles_can_do()
    {
        var html = await cora.GetStringAsync($"/roles/{it}");
        Assert.DoesNotContain("Network", html);
        Assert.DoesNotContain("CanManageUsers", html);

        foreach (var role in new[] { it, managers, adminRole })
        {
            Assert.Equal(HttpStatusCode.Forbidden,
                (await SaveAccessAsync(cora, role, "Manage", ("CanManageUsers", "true"))).StatusCode);
        }

        Assert.False(await ReadAsync(db => db.Roles.AnyAsync(role => role.AllSpacesLevel > 0)));
    }

    [Fact]
    public async Task Only_admin_gives_admin_or_a_role_that_manages_users()
    {
        foreach (var role in new[] { adminRole, managers })
        {
            Assert.Equal(HttpStatusCode.Forbidden, (await cora.GetAsync($"/roles/{role}")).StatusCode);
            foreach (var user in new[] { benId, coraId })
            {
                await AssertRefusedAsync($"/roles/{role}?handler=AddMember", ("userId", $"{user}"));
            }

            await AssertRefusedAsync($"/users/edit/{benId}",
                ("Form.Name", "Ben"), ("Form.Email", "ben@example.com"), ("RoleIds", $"{role}"));
            await AssertRefusedAsync("/users/new",
                ("Form.Name", "Dan"), ("Form.Email", "dan@example.com"), ("RoleIds", $"{role}"));
            Assert.Matches($"value=\"{role}\" disabled", await cora.GetStringAsync("/users/new"));
            Assert.DoesNotMatch($"value=\"{role}\" disabled", await admin.GetStringAsync("/users/new"));
        }

        Assert.Equal(2, await ReadAsync(db => db.UserRoles.CountAsync()));
        Assert.Equal(3, await ReadAsync(db => db.Users.CountAsync()));
    }

    [Fact]
    public async Task Only_admin_changes_roles_and_users_that_manage_users()
    {
        await AssertRefusedAsync($"/roles/{managers}?handler=RemoveMember", ("userId", $"{coraId}"));
        await AssertRefusedAsync($"/roles/edit/{managers}", ("Form.Name", "Changed"));
        await AssertRefusedAsync($"/roles/delete/{managers}");
        Assert.Equal(HttpStatusCode.Forbidden, (await cora.GetAsync($"/roles/edit/{managers}")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await cora.GetAsync($"/roles/delete/{managers}")).StatusCode);

        // The Admin is also in an ordinary role, and there is another user who manages users.
        await PostAsync(admin, $"/roles/{it}?handler=AddMember", ("userId", $"{adminId}"));
        await PostAsync(admin, $"/roles/{managers}?handler=AddMember", ("userId", $"{benId}"));
        var hr = await CreateRoleAsync(admin, "HR");
        var before = await ReadAsync(db => db.Users.OrderBy(user => user.Id).Select(user => user.PasswordHash).ToListAsync());
        foreach (var user in new[] { adminId, benId })
        {
            Assert.Equal(HttpStatusCode.Forbidden, (await cora.GetAsync($"/users/edit/{user}")).StatusCode);
            await AssertRefusedAsync($"/users/edit/{user}", ("Form.Name", "Changed"), ("Form.Email", "changed@example.com"));
            await AssertRefusedAsync($"/users/disable/{user}", ("IsDisabled", "true"));
            await AssertRefusedAsync($"/users/reset-password/{user}");
            await AssertRefusedAsync($"/roles/{it}?handler=AddMember", ("userId", $"{user}"));
            await AssertRefusedAsync($"/roles/{it}?handler=RemoveMember", ("userId", $"{user}"));
            Assert.DoesNotContain($"/users/edit/{user}\"", await cora.GetStringAsync("/users"));
            Assert.Contains($"/users/edit/{user}\"", await admin.GetStringAsync("/users"));

            // Nor are they offered to add to a role.
            Assert.DoesNotContain($"name=\"userId\" value=\"{user}\"", await cora.GetStringAsync($"/roles/{hr}?add=e"));
            Assert.Contains($"name=\"userId\" value=\"{user}\"", await admin.GetStringAsync($"/roles/{hr}?add=e"));
        }

        Assert.Equal(before, await ReadAsync(db => db.Users.OrderBy(user => user.Id).Select(user => user.PasswordHash).ToListAsync()));
        Assert.False(await ReadAsync(db => db.Users.AnyAsync(user => user.Name == "Changed" || user.DisabledAt != null)));
        Assert.Equal(4, await ReadAsync(db => db.UserRoles.CountAsync()));
    }

    [Fact]
    public async Task Losing_the_ability_counts_on_the_next_request()
    {
        Assert.Equal(HttpStatusCode.OK, (await cora.GetAsync("/users")).StatusCode);

        await SaveAccessAsync(admin, managers, "None");

        Assert.Equal(HttpStatusCode.Forbidden, (await cora.GetAsync("/users")).StatusCode);
        Assert.DoesNotContain("Settings</a>", await cora.GetStringAsync("/"));
    }

    [Fact]
    public async Task Handler_checks_admin_itself()
    {
        await using var scope = app.Services.CreateAsyncScope();
        var result = await scope.ServiceProvider.GetRequiredService<SetRoleAccessHandler>().HandleAsync(
            new SetRoleAccessCommand(coraId, managers, AccessLevel.Manage, [], true, true), CancellationToken.None);

        Assert.Equal(ChangeAccessResult.Refused, result);
    }

    private async Task AssertRefusedAsync(string address, params (string Name, string Value)[] fields) =>
        Assert.Equal((address, HttpStatusCode.Forbidden), (address, (await PostAsync(cora, address, fields)).StatusCode));

    private static Task<HttpResponseMessage> SaveAccessAsync(
        HttpClient browser, long role, string allSpaces, params (string Name, string Value)[] fields) =>
        PostAsync(browser, $"/roles/{role}?handler=Access", [("AllSpaces", allSpaces), .. fields]);

    // With the token of a page everyone can open.
    private static async Task<HttpResponseMessage> PostAsync(
        HttpClient browser, string address, params (string Name, string Value)[] fields) =>
        await browser.PostAsync(address, new FormUrlEncodedContent(await browser.AddTokenAsync("/password", fields)));

    private async Task<long> CreateRoleAsync(HttpClient browser, string name)
    {
        await browser.SubmitFormAsync("/roles/new", ("Form.Name", name));
        return await ReadAsync(db => db.Roles.Where(role => role.Name == name).Select(role => role.Id).SingleAsync());
    }

    private Task<long> GetUserIdAsync(string name) =>
        ReadAsync(db => db.Users.Where(user => user.Name == name).Select(user => user.Id).SingleAsync());

    private async Task<TResult> ReadAsync<TResult>(Func<WikiDbContext, Task<TResult>> read)
    {
        await using var scope = app.Services.CreateAsyncScope();
        return await read(scope.ServiceProvider.GetRequiredService<WikiDbContext>());
    }
}
