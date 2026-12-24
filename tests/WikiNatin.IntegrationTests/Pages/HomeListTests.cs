using System.Net;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using WikiNatin.Data;
using WikiNatin.Web.Features.Permissions;

namespace WikiNatin.IntegrationTests.Pages;

// Drafts and recently updated pages on the home page. Cora has one role.
//
//   Network
//     Wi-Fi      section
//       Reset    page
//     Router     page
public class HomeListTests(PostgresFixture postgres) : IClassFixture<PostgresFixture>, IAsyncLifetime
{
    private const string Drafts = "Your drafts";
    private const string Updated = "Recently updated";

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
    public async Task Updated_pages_are_listed_once_the_last_saved_first_with_who_did_it()
    {
        await app.GiveAsync(role, AccessPlace.ForSpace(space), AccessLevel.Edit);
        Assert.Equal(["Router", "Reset"], (await ReadListAsync(admin, Updated)).Titles);

        await cora.SubmitFormAsync($"/pages/edit/{reset}", ("Form.Title", "Reset it"), ("RevisionNumber", "1"));

        var list = await ReadListAsync(admin, Updated);
        Assert.Equal(["Reset it", "Router"], list.Titles);
        Assert.Contains("Network › Wi-Fi", list.Html);
        Assert.Contains("Cora · ", list.Html);

        // A draft is not a change yet.
        await SaveDraftAsync(cora, $"/pages/edit/{router}", "Secret plan");
        Assert.DoesNotContain("Secret plan", await admin.GetStringAsync("/"));
    }

    [Fact]
    public async Task Updated_pages_someone_cannot_view_are_left_out_and_only_a_few_are_shown()
    {
        await app.GiveAsync(role, AccessPlace.ForNode(wifi), AccessLevel.View);
        Assert.Equal(["Reset"], (await ReadListAsync(cora, Updated)).Titles);

        await admin.SubmitFormAsync($"/pages/delete/{reset}");
        Assert.DoesNotContain(Updated, await cora.GetStringAsync("/"));

        for (var number = 1; number <= 9; number++)
        {
            await app.CreatePageAsync(space, $"Page {number}");
        }

        Assert.Equal(
            Enumerable.Range(2, 8).Reverse().Select(number => $"Page {number}"), (await ReadListAsync(admin, Updated)).Titles);
    }

    [Fact]
    public async Task Drafts_lead_back_to_the_form_and_only_their_writer_sees_them()
    {
        var addresses = new[] { $"/pages/edit/{reset}", $"/pages/new/{space}", $"/pages/new/{space}?section={wifi}" };
        await SaveDraftAsync(admin, addresses[0], "");
        await SaveDraftAsync(admin, addresses[1], "");
        await SaveDraftAsync(admin, addresses[2], "Guest network");

        var list = await ReadListAsync(admin, Drafts);

        Assert.Equal(["Guest network", "New page without a title", "Reset"], list.Titles);
        Assert.Equal(["Network › Wi-Fi", "Network", "Network › Wi-Fi"], Regex.Matches(list.Html, "<small>(Network[^<]*)<").Select(match => match.Groups[1].Value));
        Assert.Equal(addresses.Reverse(), Regex.Matches(list.Html, "href=\"([^\"]+)\"").Select(match => match.Groups[1].Value));
        foreach (var address in addresses)
        {
            Assert.Contains("Delete draft", await admin.GetStringAsync(address));
        }

        await app.GiveAsync(role, AccessPlace.ForSpace(space), AccessLevel.Manage);
        Assert.DoesNotContain(Drafts, await cora.GetStringAsync("/"));

        await admin.SubmitFormAsync(addresses[2], ("Form.Title", "Guest network"));
        Assert.Equal(["New page without a title", "Reset"], (await ReadListAsync(admin, Drafts)).Titles);
    }

    [Fact]
    public async Task Many_drafts_are_split()
    {
        for (var number = 1; number <= 6; number++)
        {
            await SaveDraftAsync(admin, $"/pages/edit/{await app.CreatePageAsync(space, $"Page {number}")}", $"Draft {number}");
        }

        Assert.Equal(["Draft 6", "Draft 5", "Draft 4", "Draft 3", "Draft 2"], (await ReadListAsync(admin, Drafts)).Titles);
        Assert.Contains("href=\"?d=2\"", await admin.GetStringAsync("/"));
        Assert.Contains("Draft 1", await admin.GetStringAsync("/?d=2"));
    }

    [Fact]
    public async Task Drafts_in_a_place_someone_cannot_edit_anymore_are_left_out()
    {
        await app.GiveAsync(role, AccessPlace.ForSpace(space), AccessLevel.Edit);
        await SaveDraftAsync(cora, $"/pages/edit/{reset}", "Mine");
        await SaveDraftAsync(cora, $"/pages/new/{space}", "At the top");
        await SaveDraftAsync(cora, $"/pages/new/{space}?section={wifi}", "Inside");
        Assert.Equal(3, (await ReadListAsync(cora, Drafts)).Titles.Count());

        await app.GiveAsync(role, AccessPlace.ForSpace(space), AccessLevel.View);
        Assert.DoesNotContain(Drafts, await cora.GetStringAsync("/"));

        await app.GiveAsync(role, AccessPlace.ForSpace(space), AccessLevel.Edit);
        await admin.SubmitFormAsync($"/sections/delete/{wifi}");
        Assert.Equal(["At the top"], (await ReadListAsync(cora, Drafts)).Titles);

        await admin.SubmitFormAsync($"/spaces/delete/{space}");
        Assert.DoesNotContain(Drafts, await cora.GetStringAsync("/"));
    }

    private static async Task SaveDraftAsync(HttpClient browser, string address, string title)
    {
        var response = await browser.PostAsync(
            $"{address}{(address.Contains('?') ? '&' : '?')}handler=Draft",
            new FormUrlEncodedContent(await browser.AddTokenAsync(
                "/account", [("Form.Title", title), ("Form.Html", "<p>Half</p>"), ("RevisionNumber", "1")])));
        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
    }

    // The names in one list of the home page.
    private static async Task<(string Html, IEnumerable<string> Titles)> ReadListAsync(HttpClient browser, string heading)
    {
        var html = WebUtility.HtmlDecode(await browser.GetStringAsync("/"));
        var list = Regex.Match(html, $"(?s)<h2>{heading}</h2>.*?</section>").Value;
        return (list, Regex.Matches(list, "class=\"row-title\">([^<]+)<").Select(match => match.Groups[1].Value));
    }
}
