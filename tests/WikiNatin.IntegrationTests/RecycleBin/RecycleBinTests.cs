using System.Net;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using WikiNatin.Data;
using WikiNatin.Web.Features.Permissions;

namespace WikiNatin.IntegrationTests.RecycleBin;

// Cora has one role. It can manage Network.
//
//   Network
//     Wi-Fi        section
//       Office     section
//         Router   page
//       Reset      page
//     Vault        private section
//       Codes      page
//     Cables       page
public class RecycleBinTests(PostgresFixture postgres) : IClassFixture<PostgresFixture>, IAsyncLifetime
{
    private const string Bin = "/settings/recycle-bin";

    private TestApp app = null!;
    private HttpClient admin = null!;
    private HttpClient cora = null!;
    private long network;
    private long wifi;
    private long office;
    private long router;
    private long reset;
    private long vault;
    private long codes;
    private long cables;

    public async Task InitializeAsync()
    {
        app = await postgres.StartAppAsync();
        admin = app.CreateClient();
        cora = app.CreateSignedOutClient();
        cora.DefaultRequestHeaders.Add("Cookie", await app.CreateUserAsync("Cora"));
        var role = await ReadAsync(async db =>
        {
            var added = new Role { Name = "IT" };
            db.Roles.Add(added);
            await db.SaveChangesAsync();
            var user = await db.Users.SingleAsync(user => user.Name == "Cora");
            db.UserRoles.Add(new IdentityUserRole<long> { UserId = user.Id, RoleId = added.Id });
            await db.SaveChangesAsync();
            return added.Id;
        });
        network = await app.CreateSpaceAsync("Network");
        wifi = await app.CreateSectionAsync(network, "Wi-Fi");
        office = await app.CreateSectionAsync(network, "Office", wifi);
        router = await app.CreatePageAsync(network, "Router", office);
        reset = await app.CreatePageAsync(network, "Reset", wifi);
        vault = await app.CreateSectionAsync(network, "Vault");
        codes = await app.CreatePageAsync(network, "Codes", vault);
        cables = await app.CreatePageAsync(network, "Cables");
        await ReadAsync(db => db.Nodes.Where(node => node.Id == vault)
            .ExecuteUpdateAsync(set => set.SetProperty(node => node.IsPrivate, true)));
        await app.GiveAsync(role, AccessPlace.ForSpace(network), AccessLevel.Manage);
    }

    public async Task DisposeAsync() => await app.DisposeAsync();

    [Fact]
    public async Task Page_comes_back_with_everything_it_had()
    {
        await admin.AttachAsync(reset, "plan.txt", "The plan"u8.ToArray());
        await admin.SubmitFormAsync($"/pages/edit/{reset}",
            ("Form.Title", "Reset"), ("Form.Html", "<p>Hold the button</p>"), ("RevisionNumber", "2"), ("TagNames", "VPN"));
        await PostAsync(admin, $"/comments/new/{reset}", ("Form.Text", "Thanks"));
        await cora.SubmitFormAsync($"/pages/delete/{reset}");
        Assert.Equal(HttpStatusCode.NotFound, (await cora.GetAsync($"/pages/{reset}")).StatusCode);

        var bin = await admin.GetStringAsync(Bin);
        Assert.Equal(["Reset"], GetNames(bin));
        Assert.Contains("<td>Network › Wi-Fi</td>", WebUtility.HtmlDecode(bin));
        var restored = await RestoreAsync(admin, reset);

        Assert.Equal($"/pages/{reset}", restored.RequestMessage!.RequestUri!.AbsolutePath);
        Assert.Contains("Restored", await restored.Content.ReadAsStringAsync());
        var page = await cora.GetStringAsync($"/pages/{reset}");
        foreach (var part in new[] { "Hold the button", "plan.txt", ">VPN<", "Thanks" })
        {
            Assert.Contains(part, page);
        }

        Assert.Contains("Reset", await cora.GetStringAsync("/search?q=button"));
        Assert.Empty(GetNames(await admin.GetStringAsync(Bin)));
    }

    [Fact]
    public async Task Section_comes_back_with_what_was_deleted_with_it_and_not_what_was_deleted_before()
    {
        await admin.SubmitFormAsync($"/pages/delete/{reset}");
        await admin.SubmitFormAsync($"/sections/delete/{wifi}");
        var bin = WebUtility.HtmlDecode(await admin.GetStringAsync(Bin));
        Assert.Equal(["Wi-Fi", "Reset"], GetNames(bin)); // Not Office and Router, which are in Wi-Fi.
        Assert.Contains("with 2 inside", bin);
        Assert.Contains("Restore “Wi-Fi” first", bin);

        // The button isn't there, but someone can have an old page open.
        var refused = await RestoreAsync(admin, reset);
        Assert.Contains("Restore that first", await refused.Content.ReadAsStringAsync());
        Assert.Equal(HttpStatusCode.NotFound, (await admin.GetAsync($"/pages/{reset}")).StatusCode);

        await RestoreAsync(admin, wifi);
        Assert.Contains("Router", await admin.GetStringAsync($"/sections/{office}"));
        Assert.Equal(HttpStatusCode.NotFound, (await admin.GetAsync($"/pages/{reset}")).StatusCode);

        await RestoreAsync(admin, reset);
        Assert.Contains("Reset", await admin.GetStringAsync($"/sections/{wifi}"));
    }

    [Fact]
    public async Task Space_comes_back_with_the_same_access()
    {
        await admin.SubmitFormAsync($"/pages/delete/{cables}");
        await admin.SubmitFormAsync($"/spaces/delete/{network}");
        var bin = WebUtility.HtmlDecode(await admin.GetStringAsync(Bin));
        Assert.Equal(["Network", "Cables"], GetNames(bin));
        Assert.Contains("with 6 inside", bin);
        Assert.Contains("Restore “Network” first", bin);

        var restored = await RestoreAsync(admin, network, isSpace: true);

        Assert.StartsWith($"/spaces/{network}", restored.RequestMessage!.RequestUri!.AbsolutePath);
        var space = await cora.GetStringAsync($"/spaces/{network}");
        Assert.Contains("Wi-Fi", space);
        Assert.DoesNotContain("Vault", space); // Still private.
        Assert.DoesNotContain("Cables", space); // Still deleted.
        Assert.Equal(HttpStatusCode.NotFound, (await cora.GetAsync($"/pages/{codes}")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await admin.GetAsync($"/pages/{codes}")).StatusCode);
    }

    [Fact]
    public async Task Highest_deleted_place_is_the_one_to_restore_first()
    {
        await admin.SubmitFormAsync($"/pages/delete/{router}");
        await admin.SubmitFormAsync($"/sections/delete/{office}");
        await admin.SubmitFormAsync($"/sections/delete/{wifi}");
        Assert.Equal(2, Regex.Count(WebUtility.HtmlDecode(await admin.GetStringAsync(Bin)), "Restore “Wi-Fi” first"));

        await admin.SubmitFormAsync($"/spaces/delete/{network}");
        Assert.Equal(3, Regex.Count(WebUtility.HtmlDecode(await admin.GetStringAsync(Bin)), "Restore “Network” first"));
    }

    [Fact]
    public async Task Section_that_moved_takes_its_deleted_pages_along()
    {
        var other = await app.CreateSpaceAsync("Servers");
        await admin.SubmitFormAsync($"/pages/delete/{reset}");
        var move = $"/sections/move/{wifi}?space={other}";
        var seen = Regex.Match(await admin.GetStringAsync(move), "name=\"SeenChanges\" value=\"([^\"]*)\"").Groups[1].Value;
        await PostAsync(admin, move, ("SeenChanges", seen));
        Assert.Equal(other, await ReadAsync(db => db.Nodes.Where(node => node.Id == wifi).Select(node => node.SpaceId).SingleAsync()));

        await RestoreAsync(admin, reset);

        Assert.Equal(other, await ReadAsync(db => db.Nodes.Where(node => node.Id == reset).Select(node => node.SpaceId).SingleAsync()));
        Assert.Contains("Servers", await admin.GetStringAsync($"/pages/{reset}"));
    }

    [Fact]
    public async Task Only_an_admin_sees_the_bin_and_restores()
    {
        await admin.SubmitFormAsync($"/pages/delete/{codes}");

        Assert.Equal(HttpStatusCode.Forbidden, (await cora.GetAsync(Bin)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await RestoreAsync(cora, codes)).StatusCode);
        Assert.DoesNotContain(Bin, await cora.GetStringAsync("/"));
        Assert.True(await ReadAsync(db => db.Nodes.IgnoreQueryFilters().AnyAsync(node => node.Id == codes && node.DeletedAt != null)));
    }

    [Fact]
    public async Task What_is_not_in_the_bin_can_not_be_restored()
    {
        await admin.SubmitFormAsync($"/pages/delete/{cables}");
        await RestoreAsync(admin, cables);

        foreach (var (id, isSpace) in new[] { (cables, false), (999, false), (network, true), (999, true) })
        {
            Assert.Equal(HttpStatusCode.NotFound, (await RestoreAsync(admin, id, isSpace)).StatusCode);
        }
    }

    [Fact]
    public async Task Restoring_is_in_the_audit_log()
    {
        await admin.SubmitFormAsync($"/pages/delete/{cables}");
        await RestoreAsync(admin, cables);
        await admin.SubmitFormAsync($"/sections/delete/{wifi}");
        await RestoreAsync(admin, wifi);
        await admin.SubmitFormAsync($"/spaces/delete/{network}");
        await RestoreAsync(admin, network, isSpace: true);

        Assert.Equal(
            [
                (AuditAction.PageRestored, "Network › Cables", ""),
                (AuditAction.SectionRestored, "Network › Wi-Fi", "Sections and pages: 4"),
                (AuditAction.SpaceRestored, "Network", "Sections and pages: 7"),
            ],
            await ReadAsync(async db => (await db.AuditEntries.OrderBy(entry => entry.Id).ToListAsync())
                .Where(entry => entry.Action.ToString().EndsWith("Restored", StringComparison.Ordinal))
                .Select(entry => (entry.Action, entry.Subject, entry.Details)).ToList()));
        Assert.Contains("Page restored", await admin.GetStringAsync("/settings/audit?show=deleted"));
    }

    [Fact]
    public async Task Names_are_searched_and_shown_as_text()
    {
        var bold = await app.CreatePageAsync(network, "<b>100% new</b>");
        await admin.SubmitFormAsync($"/pages/delete/{bold}");
        await admin.SubmitFormAsync($"/pages/delete/{cables}");

        var found = await admin.GetStringAsync($"{Bin}?q=100%25+new");
        Assert.Contains("&lt;b&gt;100% new", found);
        Assert.DoesNotContain("<b>100", found);
        Assert.DoesNotContain("Cables", found);
        Assert.Equal(["Cables"], GetNames(await admin.GetStringAsync($"{Bin}?q=cab")));
        Assert.Contains("Nothing found", await admin.GetStringAsync($"{Bin}?q=zzz"));
    }

    private static Task<HttpResponseMessage> RestoreAsync(HttpClient browser, long id, bool isSpace = false) =>
        PostAsync(browser, $"{Bin}?handler=Restore", ("id", $"{id}"), ("isSpace", isSpace ? "true" : "false"));

    private static async Task<HttpResponseMessage> PostAsync(
        HttpClient browser, string address, params (string Name, string Value)[] fields) =>
        await browser.PostAsync(address, new FormUrlEncodedContent(await browser.AddTokenAsync("/account", fields)));

    private static IReadOnlyList<string> GetNames(string html) =>
        [.. Regex.Matches(html, "class=\"table-name\">([^<]*)<").Select(match => match.Groups[1].Value)];

    private async Task<T> ReadAsync<T>(Func<WikiDbContext, Task<T>> read)
    {
        await using var scope = app.Services.CreateAsyncScope();
        return await read(scope.ServiceProvider.GetRequiredService<WikiDbContext>());
    }
}
