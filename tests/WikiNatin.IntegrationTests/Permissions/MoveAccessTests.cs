using System.Net;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using WikiNatin.Data;
using WikiNatin.Web.Features.Permissions;
using WikiNatin.Web.Features.Sections;

namespace WikiNatin.IntegrationTests.Permissions;

// Moving to another space, and who gains or loses access by a move.
//
//   Network, IT can view it       Payroll, HR can view it
//     Wi-Fi     section             Salaries   section
//       Zones   section
//         Reset page
//       Keys    private page
//     Cables    section, Contractors can edit it
public class MoveAccessTests(PostgresFixture postgres) : IClassFixture<PostgresFixture>, IAsyncLifetime
{
    private TestApp app = null!;
    private HttpClient admin = null!;
    private HttpClient cora = null!;
    private long coraRole;
    private long it;
    private long network;
    private long wifi;
    private long zones;
    private long reset;
    private long keys;
    private long cables;
    private long payroll;
    private long salaries;

    public async Task InitializeAsync()
    {
        app = await postgres.StartAppAsync();
        admin = app.CreateClient();
        cora = app.CreateSignedOutClient();
        cora.DefaultRequestHeaders.Add("Cookie", await app.CreateUserAsync("Cora"));
        network = await app.CreateSpaceAsync("Network");
        wifi = await app.CreateSectionAsync(network, "Wi-Fi");
        zones = await app.CreateSectionAsync(network, "Zones", wifi);
        reset = await app.CreatePageAsync(network, "Reset", zones);
        keys = await app.CreatePageAsync(network, "Keys", wifi);
        cables = await app.CreateSectionAsync(network, "Cables");
        payroll = await app.CreateSpaceAsync("Payroll");
        salaries = await app.CreateSectionAsync(payroll, "Salaries");
        await ReadAsync(db => db.Nodes.Where(node => node.Id == keys)
            .ExecuteUpdateAsync(set => set.SetProperty(node => node.IsPrivate, true)));

        it = await CreateRoleAsync("IT");
        await app.GiveAsync(it, AccessPlace.ForSpace(network), AccessLevel.View);
        await app.GiveAsync(await CreateRoleAsync("HR"), AccessPlace.ForSpace(payroll), AccessLevel.View);
        await app.GiveAsync(await CreateRoleAsync("Contractors"), AccessPlace.ForNode(cables), AccessLevel.Edit);
        coraRole = await CreateRoleAsync("Leads");
        await ReadAsync(async db =>
        {
            var user = await db.Users.SingleAsync(user => user.Name == "Cora");
            db.UserRoles.Add(new IdentityUserRole<long> { UserId = user.Id, RoleId = coraRole });
            return await db.SaveChangesAsync();
        });
    }

    public async Task DisposeAsync() => await app.DisposeAsync();

    [Fact]
    public async Task Section_moves_to_another_space_with_everything_in_it()
    {
        await admin.PostAsync($"/pages/new/{network}?section={zones}&handler=Draft", new FormUrlEncodedContent(
            await admin.AddTokenAsync("/password", [("Form.Title", "My draft")])));
        var gone = await app.CreatePageAsync(network, "Gone", zones);
        await admin.SubmitFormAsync($"/pages/delete/{gone}");

        var response = await ConfirmAsync(admin, $"/sections/move/{wifi}?to={salaries}");

        Assert.Equal($"/sections/{wifi}", response.RequestMessage!.RequestUri!.AbsolutePath);
        Assert.Contains("Moved", await response.Content.ReadAsStringAsync());
        Assert.Equal([payroll], await ReadAsync(db => db.Nodes.IgnoreQueryFilters()
            .Where(node => new[] { wifi, zones, reset, keys, gone }.Contains(node.Id))
            .Select(node => node.SpaceId).Distinct().ToListAsync()));
        Assert.DoesNotContain("Wi-Fi", await admin.GetStringAsync($"/spaces/{network}"));
        Assert.Matches("(?s)Payroll.*Salaries.*Wi-Fi.*Zones", await admin.GetStringAsync($"/pages/{reset}"));
        Assert.Contains("My draft", await admin.GetStringAsync($"/pages/new/{payroll}?section={zones}"));

        // The access follows the new space. What is private stays closed.
        Assert.Equal(["HR"], await GetRolesAsync(reset));
        Assert.Empty(await GetRolesAsync(keys));
    }

    [Fact]
    public async Task Item_moves_to_the_top_level_of_another_space()
    {
        await ConfirmAsync(admin, $"/sections/move/{reset}?space={payroll}");

        Assert.Equal((payroll, (long?)null), await ReadAsync(db => db.Nodes
            .Where(node => node.Id == reset).Select(node => new ValueTuple<long, long?>(node.SpaceId, node.ParentId)).SingleAsync()));
        Assert.Contains("Reset", await admin.GetStringAsync($"/spaces/{payroll}"));
    }

    [Fact]
    public async Task Move_shows_who_gains_and_loses_access_and_waits_for_a_yes()
    {
        var address = $"/sections/move/{zones}?to={salaries}";
        var html = await admin.GetStringAsync(address);
        Assert.Contains("changes who can open it", html);
        Assert.Matches("(?s)HR</span>.*Gains access.*No access → View.*IT</span>.*Loses access.*View → No access",
            WebUtility.HtmlDecode(html));
        Assert.DoesNotContain("Contractors</span>", html);

        // Without having seen it, such as after dragging: the same page, and nothing is saved.
        var asked = await PostAsync(admin, address, "");
        Assert.Equal(HttpStatusCode.OK, asked.StatusCode);
        Assert.Contains("Gains access", await asked.Content.ReadAsStringAsync());
        Assert.Equal(network, await GetSpaceIdAsync(zones));

        // Someone changed the access in the meantime, so what they said yes to is no longer true.
        var seen = GetSeen(html);
        await app.GiveAsync(await CreateRoleAsync("Late"), AccessPlace.ForSpace(payroll), AccessLevel.Edit);
        Assert.Contains("Late</span>", await (await PostAsync(admin, address, seen)).Content.ReadAsStringAsync());
        Assert.Equal(network, await GetSpaceIdAsync(zones));

        await ConfirmAsync(admin, address);
        Assert.Equal(payroll, await GetSpaceIdAsync(zones));
    }

    [Fact]
    public async Task Move_within_a_space_warns_too_when_access_changes()
    {
        var html = await admin.GetStringAsync($"/sections/move/{reset}?to={cables}");
        Assert.Matches("(?s)Contractors</span>.*Gains access", html);
        Assert.DoesNotContain("IT</span>", html);

        Assert.DoesNotContain("changes who can open", await admin.GetStringAsync($"/sections/move/{reset}?to={wifi}"));
        await PostAsync(admin, $"/sections/move/{reset}?to={wifi}", "");
        Assert.Contains("Reset", await admin.GetStringAsync($"/sections/{wifi}"));
    }

    [Fact]
    public async Task What_was_given_on_the_item_itself_moves_along()
    {
        await app.GiveAsync(it, AccessPlace.ForNode(reset), AccessLevel.Edit);

        var html = await admin.GetStringAsync($"/sections/move/{reset}?to={salaries}");
        Assert.DoesNotContain("IT</span>", html);
        await ConfirmAsync(admin, $"/sections/move/{reset}?to={salaries}");
        Assert.Equal(["HR", "IT"], await GetRolesAsync(reset));

        // Back again, now only HR loses it.
        Assert.Matches("(?s)HR</span>.*Loses access", await admin.GetStringAsync($"/sections/move/{reset}?to={zones}"));
    }

    [Fact]
    public async Task Private_item_moves_without_a_change()
    {
        Assert.DoesNotContain("changes who can open", await admin.GetStringAsync($"/sections/move/{keys}?to={salaries}"));

        await PostAsync(admin, $"/sections/move/{keys}?to={salaries}", "");

        Assert.Equal(payroll, await GetSpaceIdAsync(keys));
        Assert.Empty(await GetRolesAsync(keys));
    }

    // The warning is worked out on its own, so it has to agree with what really happens.
    [Fact]
    public async Task Warning_says_what_really_happens()
    {
        await app.GiveAsync(it, AccessPlace.ForNode(salaries), AccessLevel.Manage);
        await app.GiveAsync(coraRole, AccessPlace.ForNode(wifi), AccessLevel.Edit);
        foreach (var place in new[] { AccessPlace.ForNode(salaries), AccessPlace.ForNode(cables), AccessPlace.ForSpace(payroll), AccessPlace.ForNode(zones) })
        {
            var before = await GetLevelsAsync(reset);
            await using var scope = app.Services.CreateAsyncScope();
            var changes = await scope.ServiceProvider.GetRequiredService<ListMoveChangesHandler>()
                .HandleAsync(new ListMoveChangesQuery(app.AdminId, reset, place), CancellationToken.None);
            Assert.Equal(MoveItemResult.Moved, await scope.ServiceProvider.GetRequiredService<MoveItemHandler>()
                .HandleAsync(new MoveItemCommand(reset, place.NodeId, app.AdminId, place.SpaceId, changes.Key), CancellationToken.None));
            var after = await GetLevelsAsync(reset);

            Assert.NotEmpty(changes.Roles);
            Assert.Equal(
                before.Keys.Union(after.Keys)
                    .Select(role => (role, before.GetValueOrDefault(role), after.GetValueOrDefault(role)))
                    .Where(role => role.Item2 != role.Item3).Order(),
                changes.Roles.Select(role => (role.RoleName, role.Before, role.After)).Order());
        }
    }

    [Fact]
    public async Task Another_space_needs_manage_and_hidden_spaces_do_not_exist()
    {
        await app.GiveAsync(coraRole, AccessPlace.ForSpace(network), AccessLevel.Manage);
        var toSpace = $"/sections/move/{reset}?space={payroll}";
        var toSection = $"/sections/move/{reset}?to={salaries}";

        Assert.DoesNotContain("Payroll", await cora.GetStringAsync($"/sections/move/{reset}?spaces=true"));
        foreach (var address in new[] { toSpace, toSection, $"/sections/move/{reset}?space=999" })
        {
            Assert.Equal(HttpStatusCode.NotFound, (await cora.GetAsync(address)).StatusCode);
            Assert.Equal(HttpStatusCode.Conflict, (await PostAsync(cora, address, "")).StatusCode);
        }

        await app.GiveAsync(coraRole, AccessPlace.ForSpace(payroll), AccessLevel.Edit);
        Assert.Contains("Payroll", await cora.GetStringAsync($"/sections/move/{reset}?spaces=true"));
        foreach (var address in new[] { toSpace, toSection })
        {
            // The roles of a place are only for who manages it.
            var html = await cora.GetStringAsync(address);
            Assert.Contains("You need Manage here", html);
            Assert.DoesNotContain("HR</span>", html);
            Assert.Equal(HttpStatusCode.Forbidden, (await PostAsync(cora, address, "")).StatusCode);
        }

        Assert.Equal(network, await GetSpaceIdAsync(reset));
        await app.GiveAsync(coraRole, AccessPlace.ForSpace(payroll), AccessLevel.Manage);
        await ConfirmAsync(cora, toSection);
        Assert.Equal(payroll, await GetSpaceIdAsync(reset));
    }

    [Fact]
    public async Task Space_with_only_one_open_section_can_be_chosen()
    {
        await app.GiveAsync(coraRole, AccessPlace.ForNode(reset), AccessLevel.Manage);
        await app.GiveAsync(coraRole, AccessPlace.ForNode(salaries), AccessLevel.Manage);

        Assert.Contains($"?space={payroll}\"", await cora.GetStringAsync($"/sections/move/{reset}?spaces=true"));
        Assert.Contains($"?to={salaries}\"", await cora.GetStringAsync($"/sections/move/{reset}?space={payroll}"));
        await ConfirmAsync(cora, $"/sections/move/{reset}?to={salaries}");
        Assert.Equal(payroll, await GetSpaceIdAsync(reset));
    }

    [Fact]
    public async Task Hidden_items_inside_are_counted()
    {
        await app.GiveAsync(coraRole, AccessPlace.ForSpace(network), AccessLevel.Manage);

        var html = await cora.GetStringAsync($"/sections/move/{wifi}?to={cables}");

        Assert.Contains("that you can’t see: 1.", WebUtility.HtmlDecode(html));
        Assert.DoesNotContain("Keys", html);
    }

    [Fact]
    public async Task Moves_in_opposite_directions_at_the_same_moment_both_finish()
    {
        // Gets the cookie for forms first. Otherwise both requests would get their own, and one would be refused.
        await admin.GetStringAsync("/password");
        for (var round = 0; round < 5; round++)
        {
            var one = await app.CreatePageAsync(network, "One");
            var two = await app.CreatePageAsync(payroll, "Two");

            var answers = await Task.WhenAll(
                ConfirmAsync(admin, $"/sections/move/{one}?space={payroll}"), ConfirmAsync(admin, $"/sections/move/{two}?space={network}"));

            Assert.All(answers, answer => Assert.Equal(HttpStatusCode.OK, answer.StatusCode));

            Assert.Equal((payroll, network), (await GetSpaceIdAsync(one), await GetSpaceIdAsync(two)));
        }
    }

    // Opens the page, sees the changes and presses the button.
    private static async Task<HttpResponseMessage> ConfirmAsync(HttpClient browser, string address) =>
        await PostAsync(browser, address, GetSeen(await browser.GetStringAsync(address)));

    private static string GetSeen(string html) => Regex.Match(html, "name=\"SeenChanges\" value=\"([^\"]*)\"").Groups[1].Value;

    private static async Task<HttpResponseMessage> PostAsync(HttpClient browser, string address, string seen) =>
        await browser.PostAsync(address, new FormUrlEncodedContent(await browser.AddTokenAsync("/password", [("SeenChanges", seen)])));

    private Task<long> GetSpaceIdAsync(long id) =>
        ReadAsync(db => db.Nodes.Where(node => node.Id == id).Select(node => node.SpaceId).SingleAsync());

    private async Task<List<string>> GetRolesAsync(long id) => [.. (await GetLevelsAsync(id)).Keys.Order()];

    // What each role can do, without Admin.
    private async Task<Dictionary<string, AccessLevel>> GetLevelsAsync(long id)
    {
        await using var scope = app.Services.CreateAsyncScope();
        return (await scope.ServiceProvider.GetRequiredService<ListAccessHandler>()
            .HandleAsync(new ListAccessQuery(app.AdminId, AccessPlace.ForNode(id)), CancellationToken.None))
            .Where(role => role.RoleName != Role.Admin)
            .ToDictionary(role => role.RoleName, role => role.Level);
    }

    private Task<long> CreateRoleAsync(string name) => ReadAsync(async db =>
    {
        var role = new Role { Name = name };
        db.Roles.Add(role);
        await db.SaveChangesAsync();
        return role.Id;
    });

    private async Task<T> ReadAsync<T>(Func<WikiDbContext, Task<T>> read)
    {
        await using var scope = app.Services.CreateAsyncScope();
        return await read(scope.ServiceProvider.GetRequiredService<WikiDbContext>());
    }
}
