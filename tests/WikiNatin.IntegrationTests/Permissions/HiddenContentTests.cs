using System.Net;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using WikiNatin.Data;

namespace WikiNatin.IntegrationTests.Permissions;

// People only see what their roles allow. How the level is worked out is in AccessTests. Cora has one role.
//
//   Network
//     Wi-Fi            section
//       Reset          page
//     Vault            private section
//       Router         page
//   Payroll
//     Salaries         section
//       Bonus          page
public class HiddenContentTests(PostgresFixture postgres) : IClassFixture<PostgresFixture>, IAsyncLifetime
{
    private static readonly string[] Names = ["Network", "Wi-Fi", "Reset", "Vault", "Router", "Payroll", "Salaries", "Bonus"];

    private readonly Dictionary<string, long> ids = [];
    private TestApp app = null!;
    private HttpClient admin = null!;
    private HttpClient cora = null!;
    private long role;

    public async Task InitializeAsync()
    {
        app = await postgres.StartAppAsync();
        admin = app.CreateClient();
        cora = app.CreateSignedOutClient();
        cora.DefaultRequestHeaders.Add("Cookie", await app.CreateUserAsync("Cora"));
        role = await ChangeAsync(async db =>
        {
            var added = new Role { Name = "IT" };
            db.Roles.Add(added);
            await db.SaveChangesAsync();
            var user = await db.Users.Where(user => user.Name == "Cora").Select(user => user.Id).SingleAsync();
            db.UserRoles.Add(new IdentityUserRole<long> { UserId = user, RoleId = added.Id });
            return added;
        }, added => added.Id);

        ids["Network"] = await app.CreateSpaceAsync("Network", "About Network");
        ids["Wi-Fi"] = await app.CreateSectionAsync(ids["Network"], "Wi-Fi");
        ids["Reset"] = await app.CreatePageAsync(ids["Network"], "Reset", ids["Wi-Fi"]);
        ids["Vault"] = await app.CreateSectionAsync(ids["Network"], "Vault");
        ids["Router"] = await app.CreatePageAsync(ids["Network"], "Router", ids["Vault"]);
        ids["Payroll"] = await app.CreateSpaceAsync("Payroll", "About Payroll");
        ids["Salaries"] = await app.CreateSectionAsync(ids["Payroll"], "Salaries");
        ids["Bonus"] = await app.CreatePageAsync(ids["Payroll"], "Bonus", ids["Salaries"]);
        await ChangeAsync(db => db.Nodes.Where(node => node.Title == "Vault")
            .ExecuteUpdateAsync(set => set.SetProperty(node => node.IsPrivate, true)), _ => 0);

        // Two saves, so the page also has an old version.
        foreach (var page in new[] { "Reset", "Router", "Bonus" })
        {
            await admin.SubmitFormAsync($"/pages/edit/{ids[page]}",
                ("Form.Title", page), ("Form.Html", "<p>Words</p>"), ("RevisionNumber", "1"));
        }
    }

    public async Task DisposeAsync() => await app.DisposeAsync();

    // Goes through every address in the app, so a new page is covered without writing a test.
    [Fact]
    public async Task Every_address_of_hidden_content_answers_as_if_it_does_not_exist()
    {
        await GiveAsync("Network", AccessLevel.Manage);
        var checkedAddresses = 0;
        foreach (var (route, kind) in GetContentRoutes())
        {
            var (visible, hidden) = kind switch
            {
                "Space" => ("Network", new[] { "Payroll" }),
                "Section" => ("Wi-Fi", ["Vault", "Salaries"]),
                _ => ("Reset", ["Router", "Bonus"]),
            };
            var missing = await ReadAsync(cora, Fill(route, 999));
            Assert.Equal((route, HttpStatusCode.NotFound), (route, missing.Status));
            foreach (var name in hidden)
            {
                Assert.Equal((route, name, missing), (route, name, await ReadAsync(cora, Fill(route, ids[name]))));
            }

            // Otherwise a mistake in this test could look like everything is hidden.
            var forAdmin = await ReadAsync(admin, Fill(route, ids[visible]));
            Assert.Equal((route, forAdmin.Status), (route, (await ReadAsync(cora, Fill(route, ids[visible]))).Status));
            checkedAddresses += forAdmin.Status == HttpStatusCode.OK ? 1 : 0;
        }

        Assert.True(checkedAddresses >= 14, $"Only {checkedAddresses} addresses were checked.");
    }

    [Fact]
    public async Task Hidden_places_in_the_address_are_refused_too()
    {
        await GiveAsync("Network", AccessLevel.Manage);
        foreach (var address in new[]
        {
            $"/pages/new/{ids["Network"]}?section={ids["Vault"]}",
            $"/sections/new/{ids["Network"]}?section={ids["Vault"]}",
            $"/sections/move/{ids["Reset"]}?to={ids["Vault"]}",
            $"/sections/copy/{ids["Reset"]}?to={ids["Vault"]}",
            $"/access?space={ids["Payroll"]}",
            $"/access?item={ids["Router"]}",
        })
        {
            Assert.Equal((address, HttpStatusCode.NotFound), (address, (await cora.GetAsync(address)).StatusCode));
        }
    }

    [Fact]
    public async Task Lists_and_the_sidebar_leave_hidden_content_out()
    {
        await GiveAsync("Network", AccessLevel.Manage);
        cora.DefaultRequestHeaders.Add("Cookie", $"open-sections={ids["Vault"]}.{ids["Wi-Fi"]}");
        foreach (var address in new[]
        {
            "/",
            $"/spaces/{ids["Network"]}",
            $"/spaces/{ids["Network"]}?arrange=true",
            $"/sections/{ids["Wi-Fi"]}",
            $"/sections/tree/{ids["Wi-Fi"]}",
            $"/pages/{ids["Reset"]}",
            $"/pages/history/{ids["Reset"]}",
            $"/sections/move/{ids["Reset"]}",
            $"/sections/copy/{ids["Reset"]}",
        })
        {
            AssertShowsNothingOf(await cora.GetStringAsync(address), address, "Vault", "Router", "Payroll", "Salaries", "Bonus");
        }

        Assert.Contains("Wi-Fi", await cora.GetStringAsync($"/spaces/{ids["Network"]}"));
        Assert.Contains("Vault", await admin.GetStringAsync($"/spaces/{ids["Network"]}"));
    }

    [Fact]
    public async Task Home_and_spaces_show_nothing_without_a_role_and_say_why()
    {
        AssertShowsNothingOf(await cora.GetStringAsync("/"), "/", Names);
        var html = await cora.GetStringAsync("/spaces");

        AssertShowsNothingOf(html, "/spaces", Names);
        Assert.Contains("Ask an Admin", html);
        Assert.DoesNotContain("href=\"/spaces/new\"", html);
    }

    [Fact]
    public async Task Counts_and_last_saves_leave_out_what_is_hidden()
    {
        await GiveAsync("Network", AccessLevel.View);
        var inside = await app.CreatePageAsync(ids["Network"], "Secret", ids["Wi-Fi"]);
        Assert.Contains("2 items", await cora.GetStringAsync($"/spaces/{ids["Network"]}"));

        // The newest save in the space is now in a page Cora can't view.
        await ChangeAsync(db => db.Nodes.Where(node => node.Id == inside)
            .ExecuteUpdateAsync(set => set.SetProperty(node => node.IsPrivate, true)), _ => 0);
        await admin.SubmitFormAsync($"/pages/edit/{inside}", ("Form.Title", "Secret"), ("RevisionNumber", "1"));
        await ChangeAsync(db => db.PageRevisions.Where(revision => revision.NodeId != inside)
            .ExecuteUpdateAsync(set => set.SetProperty(revision => revision.AuthorId, (long?)null)), _ => 0);

        Assert.Contains("1 item<", await cora.GetStringAsync($"/spaces/{ids["Network"]}"));
        Assert.Contains("Test user · ", await admin.GetStringAsync("/spaces"));
        Assert.DoesNotContain("Test user · ", await cora.GetStringAsync("/spaces"));
    }

    [Fact]
    public async Task Names_above_a_section_are_shown_without_links()
    {
        var deep = await app.CreateSectionAsync(ids["Network"], "Deep", ids["Vault"]);
        await GiveAsync("Deep", AccessLevel.Edit, deep);

        foreach (var address in new[] { $"/sections/{deep}", $"/pages/new/{ids["Network"]}?section={deep}", $"/sections/new/{ids["Network"]}?section={deep}" })
        {
            var html = await cora.GetStringAsync(address);
            Assert.DoesNotContain($"/spaces/{ids["Network"]}\"", html);
            Assert.DoesNotContain($"/sections/{ids["Vault"]}/", html);
            AssertShowsNothingOf(html, address, "Wi-Fi", "Router", "About Network");
        }

        Assert.Matches("(?s)<li>Network</li>\\s*<li>Vault</li>", await cora.GetStringAsync($"/sections/{deep}"));
    }

    [Fact]
    public async Task Limited_sections_have_a_lock()
    {
        var html = await admin.GetStringAsync($"/spaces/{ids["Network"]}");

        // In the list and in the sidebar, only behind Vault.
        Assert.Equal(2, Regex.Count(html, "Vault<span class=\"private-icon\""));
        Assert.Equal(2, Regex.Count(html, "class=\"private-icon\""));
    }

    [Fact]
    public async Task Losing_a_role_counts_on_the_next_request()
    {
        await GiveAsync("Network", AccessLevel.View);
        Assert.Equal(HttpStatusCode.OK, (await cora.GetAsync($"/pages/{ids["Reset"]}")).StatusCode);

        await ChangeAsync(db => db.UserRoles.Where(member => member.RoleId == role).ExecuteDeleteAsync(), _ => 0);

        Assert.Equal(HttpStatusCode.NotFound, (await cora.GetAsync($"/pages/{ids["Reset"]}")).StatusCode);
    }

    [Fact]
    public async Task Only_a_role_that_can_makes_spaces_and_it_manages_them()
    {
        Assert.Equal(HttpStatusCode.Forbidden, (await cora.GetAsync("/spaces/new")).StatusCode);
        var refused = await cora.PostAsync("/spaces/new", new FormUrlEncodedContent(
            await cora.AddTokenAsync("/account", [("Form.Name", "Mine")])));
        Assert.Equal(HttpStatusCode.Forbidden, refused.StatusCode);

        await ChangeAsync(db => db.Roles.Where(item => item.Id == role)
            .ExecuteUpdateAsync(set => set.SetProperty(item => item.CanCreateSpaces, true)), _ => 0);
        Assert.Contains("href=\"/spaces/new\"", await cora.GetStringAsync("/spaces"));
        var made = await cora.SubmitFormAsync("/spaces/new", ("Form.Name", "Mine"));

        Assert.Equal(HttpStatusCode.OK, made.StatusCode);
        Assert.Contains("href=\"/access?", await made.Content.ReadAsStringAsync());
        var grant = await ChangeAsync(db => db.Grants.SingleAsync(), grant => grant);
        Assert.Equal((role, AccessLevel.Manage), (grant.RoleId, grant.Level));

        // Admin needs no grant.
        var theirs = await admin.SubmitFormAsync("/spaces/new", ("Form.Name", "Theirs"));
        Assert.DoesNotContain("can manage it", await theirs.Content.ReadAsStringAsync());
        Assert.Equal(1, await ChangeAsync(db => db.Grants.CountAsync(), count => count));
    }

    [Fact]
    public async Task New_space_goes_to_the_smallest_role_that_can_make_spaces()
    {
        // IT has only Cora, but can't create spaces. Writers has one person more than Editors.
        var editors = await ChangeAsync(async db =>
        {
            var users = await db.Users.OrderByDescending(user => user.Name == "Cora").Select(user => user.Id).ToListAsync();
            var writers = new Role { Name = "Writers", CanCreateSpaces = true };
            var added = new Role { Name = "Editors <b> & é", CanCreateSpaces = true };
            db.Roles.AddRange(writers, added);
            await db.SaveChangesAsync();
            db.UserRoles.AddRange(
                new IdentityUserRole<long> { UserId = users[0], RoleId = writers.Id },
                new IdentityUserRole<long> { UserId = users[1], RoleId = writers.Id },
                new IdentityUserRole<long> { UserId = users[0], RoleId = added.Id });
            return added;
        }, added => added.Id);

        var made = await cora.SubmitFormAsync("/spaces/new", ("Form.Name", "Mine"));

        // The person hears who else can manage it, and an Admin can look it up.
        Assert.Contains("Space created. Everyone in “Editors <b> & é” can manage it.",
            WebUtility.HtmlDecode(await made.Content.ReadAsStringAsync()));
        Assert.DoesNotContain("Editors <b>", await made.Content.ReadAsStringAsync());
        var grant = await ChangeAsync(db => db.Grants.SingleAsync(), grant => grant);
        Assert.Equal((editors, AccessLevel.Manage), (grant.RoleId, grant.Level));
        var entry = await ChangeAsync(db => db.AuditEntries.SingleAsync(), entry => entry);
        Assert.Equal((AuditAction.AccessChanged, "Mine", "Cora", "Editors <b> & é: None → Manage"),
            (entry.Action, entry.Subject, entry.ActorName, entry.Details));
    }

    // Every page about one space, section or page. New pages and sections are about the space they go in.
    private List<(string Route, string Kind)> GetContentRoutes() =>
        [.. app.Services.GetRequiredService<EndpointDataSource>().Endpoints
            .OfType<RouteEndpoint>()
            .Select(endpoint => endpoint.RoutePattern.RawText!)
            .Where(route => Regex.IsMatch(route, "^(spaces|sections|pages)/.*\\{(id|spaceId):"))
            .Distinct()
            .Select(route => (route, route.Contains("{spaceId:") || route.StartsWith("spaces/") ? "Space"
                : route.StartsWith("sections/") ? "Section" : "Page"))];

    private static string Fill(string route, long id) =>
        "/" + Regex.Replace(Regex.Replace(route, "/\\{slug\\?\\}", ""), "\\{(\\w+)[^}]*\\}",
            match => match.Groups[1].Value == "number" ? "1" : $"{id}");

    private static async Task<(HttpStatusCode Status, string Body)> ReadAsync(HttpClient browser, string address)
    {
        var response = await browser.GetAsync(address);
        return (response.StatusCode, await response.ReadWithoutTokenAsync());
    }

    private static void AssertShowsNothingOf(string html, string address, params string[] names)
    {
        foreach (var name in names)
        {
            Assert.False(html.Contains(name), $"{address} shows {name}.");
        }
    }

    private Task GiveAsync(string name, AccessLevel level, long? item = null) => ChangeAsync(db =>
    {
        db.Grants.Add(new Grant
        {
            RoleId = role,
            SpaceId = item is null ? ids[name] : null,
            NodeId = item,
            Level = level,
        });
        return Task.FromResult(0);
    }, _ => 0);

    private async Task<TResult> ChangeAsync<T, TResult>(Func<WikiDbContext, Task<T>> change, Func<T, TResult> getResult)
    {
        await using var scope = app.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<WikiDbContext>();
        var result = await change(db);
        await db.SaveChangesAsync();
        return getResult(result);
    }
}
