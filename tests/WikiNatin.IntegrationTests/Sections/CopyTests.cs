using System.Net;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using WikiNatin.Data;
using WikiNatin.Web.Features.Permissions;

namespace WikiNatin.IntegrationTests.Sections;

//   Network                       Payroll
//     Wi-Fi     section             Salaries   section
//       Zones   section
//         Reset page, saved twice
//       Keys    private page
//       Vault   private section
//         Code  page
public class CopyTests(PostgresFixture postgres) : IClassFixture<PostgresFixture>, IAsyncLifetime
{
    private TestApp app = null!;
    private HttpClient admin = null!;
    private HttpClient cora = null!;
    private long coraId;
    private long role;
    private long network;
    private long wifi;
    private long zones;
    private long reset;
    private long keys;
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
        var vault = await app.CreateSectionAsync(network, "Vault", wifi);
        await app.CreatePageAsync(network, "Code", vault);
        payroll = await app.CreateSpaceAsync("Payroll");
        salaries = await app.CreateSectionAsync(payroll, "Salaries");
        await admin.SubmitFormAsync($"/pages/edit/{reset}",
            ("Form.Title", "Reset"), ("Form.Html", "<p>Newest text</p>"), ("RevisionNumber", "1"));
        role = await ReadAsync(async db =>
        {
            await db.Nodes.Where(node => node.Id == keys || node.Id == vault)
                .ExecuteUpdateAsync(set => set.SetProperty(node => node.IsPrivate, true));
            var added = new Role { Name = "IT" };
            db.Roles.Add(added);
            await db.SaveChangesAsync();
            coraId = await db.Users.Where(user => user.Name == "Cora").Select(user => user.Id).SingleAsync();
            db.UserRoles.Add(new IdentityUserRole<long> { UserId = coraId, RoleId = added.Id });
            await db.SaveChangesAsync();
            return added.Id;
        });
    }

    public async Task DisposeAsync() => await app.DisposeAsync();

    [Fact]
    public async Task Page_is_copied_with_only_its_newest_version()
    {
        await app.GiveAsync(role, AccessPlace.ForSpace(network), AccessLevel.Edit);

        var response = await cora.SubmitFormAsync($"/sections/copy/{reset}", ("Form.Name", "  Reset 2  "));

        var html = await response.Content.ReadAsStringAsync();
        Assert.Contains("Copied", html);
        Assert.Contains("Newest text", html);
        Assert.Contains("Last edited by Cora", html);
        var copy = await FindAsync("Reset 2");
        Assert.Equal($"/pages/{copy.Id}", response.RequestMessage!.RequestUri!.AbsolutePath);
        Assert.Equal((network, (long?)null, coraId), (copy.SpaceId, copy.ParentId, copy.CreatedById));
        var revision = await ReadAsync(db => db.PageRevisions.SingleAsync(revision => revision.NodeId == copy.Id));
        Assert.Equal((1, "Reset 2", "Newest text", coraId),
            (revision.Number, revision.Title, revision.PlainText.Trim(), revision.AuthorId));

        // The original stays as it was, and changing the copy doesn't change it.
        await cora.SubmitFormAsync($"/pages/edit/{copy.Id}",
            ("Form.Title", "Reset 2"), ("Form.Html", "<p>Other</p>"), ("RevisionNumber", "1"));
        Assert.Contains("Newest text", await cora.GetStringAsync($"/pages/{reset}"));
        Assert.Equal(2, await ReadAsync(db => db.PageRevisions.CountAsync(revision => revision.NodeId == reset)));
    }

    [Fact]
    public async Task Section_is_copied_with_everything_in_it_except_what_is_limited_or_deleted()
    {
        await app.GiveAsync(role, AccessPlace.ForNode(zones), AccessLevel.Edit);
        var gone = await app.CreatePageAsync(network, "Gone", zones);
        await admin.SubmitFormAsync($"/pages/delete/{gone}");
        await app.CreateSectionAsync(network, "Empty", zones);

        // Admin can see the limited items, and they are left out all the same.
        await admin.SubmitFormAsync($"/sections/copy/{wifi}?to={salaries}", ("Form.Name", "Wi-Fi"));

        Assert.Equal(["Salaries", "Wi-Fi", "Zones", "Reset", "Empty"], await ListAsync(payroll));
        Assert.Equal(["Wi-Fi", "Zones", "Reset", "Keys", "Vault", "Code", "Empty"], await ListAsync(network));

        // The access stays behind too.
        Assert.Equal(1, await ReadAsync(db => db.Grants.CountAsync()));
        Assert.Equal(HttpStatusCode.NotFound, (await cora.GetAsync($"/spaces/{payroll}")).StatusCode);
    }

    [Fact]
    public async Task Copy_can_go_next_to_the_original_and_new_content_still_gets_a_free_number()
    {
        await admin.SubmitFormAsync($"/sections/copy/{zones}?to={wifi}", ("Form.Name", "Zones"));
        await admin.SubmitFormAsync($"/sections/copy/{zones}?to={wifi}", ("Form.Name", "Zones"));
        var after = await app.CreatePageAsync(network, "After", wifi);

        Assert.Equal(["Zones", "Keys", "Vault", "Zones", "Zones", "After"], await ReadAsync(db => db.Nodes
            .Where(node => node.ParentId == wifi).OrderBy(node => node.Position).Select(node => node.Title).ToListAsync()));
        Assert.Equal(after, await ReadAsync(db => db.Nodes.MaxAsync(node => node.Id)));
    }

    [Fact]
    public async Task Limited_page_warns_that_its_copy_is_open()
    {
        Assert.Contains("its copy won’t be", WebUtility.HtmlDecode(await admin.GetStringAsync($"/sections/copy/{keys}")));
        Assert.DoesNotContain("its copy won’t be", WebUtility.HtmlDecode(await admin.GetStringAsync($"/sections/copy/{reset}")));

        await admin.SubmitFormAsync($"/sections/copy/{keys}", ("Form.Name", "Open keys"));

        Assert.False((await FindAsync("Open keys")).IsPrivate);
    }

    [Fact]
    public async Task Copying_needs_view_on_the_item_and_edit_on_the_place()
    {
        await app.GiveAsync(role, AccessPlace.ForSpace(network), AccessLevel.View);
        var toSection = $"/sections/copy/{reset}?to={salaries}";
        var here = $"/sections/copy/{reset}";

        // Can't add anything anywhere, so there is no button.
        Assert.DoesNotContain("/sections/copy/", await cora.GetStringAsync($"/pages/{reset}"));
        Assert.Matches("<button[^>]* disabled", await cora.GetStringAsync(here));
        Assert.Equal(HttpStatusCode.Forbidden, (await PostAsync(here)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await cora.GetAsync(toSection)).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await PostAsync(toSection)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await PostAsync($"/sections/copy/{keys}?to={salaries}")).StatusCode);

        await app.GiveAsync(role, AccessPlace.ForNode(salaries), AccessLevel.Edit);
        Assert.Contains("/sections/copy/", await cora.GetStringAsync($"/pages/{reset}"));
        Assert.Contains("/sections/copy/", await cora.GetStringAsync($"/sections/{zones}"));

        // Nothing tells that something limited is in it.
        var html = await cora.GetStringAsync($"/sections/copy/{wifi}?to={salaries}");
        Assert.DoesNotContain("Keys", html);
        Assert.DoesNotContain("Vault", html);

        // Still can't open the limited page, also not by copying it.
        Assert.Equal(HttpStatusCode.NotFound, (await PostAsync($"/sections/copy/{keys}?to={salaries}")).StatusCode);
        Assert.Equal(["Salaries"], await ListAsync(payroll));
        Assert.Equal(HttpStatusCode.OK, (await PostAsync(toSection)).StatusCode);
        Assert.Equal(["Salaries", "Copy"], await ListAsync(payroll));
    }

    [Fact]
    public async Task Wrong_places_and_names_are_refused_and_nothing_is_saved()
    {
        var before = await ReadAsync(db => db.Nodes.CountAsync());

        // Into itself, into something in it, into a page, and missing.
        foreach (var place in new[] { wifi, zones, reset, 999 })
        {
            var address = $"/sections/copy/{wifi}?to={place}";
            Assert.Equal((place, HttpStatusCode.NotFound), (place, (await admin.GetAsync(address)).StatusCode));
            Assert.Equal((place, HttpStatusCode.Conflict), (place, (await PostAsync(address, admin)).StatusCode));
        }

        foreach (var name in new[] { "", "   ", new string('a', 201), "a\0b" })
        {
            var html = await (await admin.SubmitMultipartFormAsync($"/sections/copy/{reset}?to={wifi}", ("Form.Name", name))).Content.ReadAsStringAsync();
            Assert.Contains("input-validation-error", html);
        }

        Assert.Equal(HttpStatusCode.BadRequest, (await PostAsync($"/sections/copy/{reset}?to=abc", admin)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await admin.GetAsync($"/sections/copy/{reset}?to=abc")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await admin.PostAsync($"/sections/copy/{reset}", null)).StatusCode);
        Assert.Equal(before, await ReadAsync(db => db.Nodes.CountAsync()));
    }

    [Fact]
    public async Task Name_starts_as_the_same_and_stays_when_another_place_is_opened()
    {
        Assert.Matches("name=\"Form.Name\"[^>]*value=\"Reset\"|value=\"Reset\"[^>]*name=\"Form.Name\"", await admin.GetStringAsync($"/sections/copy/{reset}"));

        var html = await admin.GetStringAsync($"/sections/copy/{reset}?to={wifi}&name=%22%3E%3Cscript%3Ealert(1)");
        Assert.DoesNotContain("<script>alert", html);
        Assert.Contains("&lt;script&gt;alert(1)", html);
        Assert.Contains("value=\"Mine\"", await admin.GetStringAsync($"/sections/copy/{reset}?spaces=true&name=Mine"));
    }

    private async Task<HttpResponseMessage> PostAsync(string address, HttpClient? browser = null) =>
        await (browser ?? cora).PostAsync(address, new FormUrlEncodedContent(
            await (browser ?? cora).AddTokenAsync("/password", [("Form.Name", "Copy")])));

    private Task<Node> FindAsync(string title) => ReadAsync(db => db.Nodes.SingleAsync(node => node.Title == title));

    private Task<List<string>> ListAsync(long space) => ReadAsync(db => db.Nodes
        .Where(node => node.SpaceId == space).OrderBy(node => node.Id).Select(node => node.Title).ToListAsync());

    private async Task<T> ReadAsync<T>(Func<WikiDbContext, Task<T>> read)
    {
        await using var scope = app.Services.CreateAsyncScope();
        return await read(scope.ServiceProvider.GetRequiredService<WikiDbContext>());
    }
}
